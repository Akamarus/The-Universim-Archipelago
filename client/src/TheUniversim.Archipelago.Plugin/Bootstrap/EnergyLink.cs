using Game.Actors.Urban.Buildings;
using Game.Services;
using TheUniversim.Archipelago.Core.Progression;
using TheUniversim.Archipelago.Plugin.Hooks;
using UnityEngine;

namespace TheUniversim.Archipelago.Plugin.Bootstrap;

internal sealed partial class ClientCompositionRoot
{
    private sealed partial class PlaySession
    {
        private readonly EnergyBudget _energy = new();
        private bool _energyBusy;
        internal bool EnergyAllowed { get; private set; }
        internal bool EnergyEnabled { get; set; }

        private void ConfigureEnergy(IReadOnlyDictionary<string, object> slot)
        {
            // Legacy rooms retain the original preview's manual opt-in.
            bool configured = slot.TryGetValue("energy_link", out var value);
            EnergyAllowed = !configured || value?.ToString() == "1";
            if (!_connectedOnce) EnergyEnabled = configured && EnergyAllowed;
            if (!EnergyAllowed) EnergyEnabled = false;
        }
        private string _energyState = "Waiting for next tick.";
        private string _lastTransfer = "";
        internal string EnergyStatus => !EnergyEnabled ? "Off" : _energyState + "\n" + _lastTransfer;

        private void TickEnergy()
        {
            if (!EnergyAllowed || !EnergyEnabled || !_online || _energyBusy || ResearchHooks.Rules != _rules) return;
            if (!_rules.Powered) { _energyState = "Generate electricity first."; return; }
            var game = GameInfo.Instance;
            if (game == null || game.IsGamePaused || game.Status != GameInfo.StatusType.RUNNING) return;
            var town = Game.Planet.PlanetInfo.Instance?.PlanetActor?.SettlementController;
            if (town == null) return;
            var batteries = town.Buildings.OfType<PowerBatteryActor>()
                .Where(x => x != null && x.IsFinished && !x.IsDestroyed && x.IsActive &&
                            !x.WaterShortage && x.MaxQuantity > 0).ToArray();
            long capacity = batteries.Sum(x => (long)x.MaxQuantity);
            if (capacity == 0) { _energyState = "No active, finished battery."; return; }
            long charge = batteries.Sum(x => (long)x.Quantity);
            _energyState = $"Battery charge   {charge} / {capacity}";
            int plan = EnergyBudget.Plan(charge, capacity);
            if (plan == 0) return;

            // Apply confirmed withdrawals only on the game thread, after rechecking demand.
            if (plan < 0 && _energy.Available(-plan) > 0)
            {
                foreach (var battery in batteries)
                {
                    int units = Math.Min(battery.MaxQuantity - battery.Quantity, _energy.Available(-plan));
                    if (units <= 0) continue;
                    int before = battery.Quantity;
                    battery.AddElectricity(units, false);
                    int added = battery.Quantity - before;
                    _energy.Applied(added);
                    plan += added;
                }
                return;
            }
            if (!_energy.Begin(Time.realtimeSinceStartup)) return;
            long joules;
            if (plan > 0)
            {
                int removed = 0;
                foreach (var battery in batteries)
                {
                    int before = battery.Quantity;
                    if (before <= 0) continue;
                    battery.SubstractElectricity(Math.Min(before, plan - removed));
                    removed += before - battery.Quantity;
                    if (removed >= plan) break;
                }
                if (removed <= 0) return;
                joules = removed * EnergyBudget.JoulesPerUnit;
            }
            else joules = -_energy.Request(-plan);
            _energyBusy = true;
            _ = TransferEnergy(joules, _epoch);
        }

        private async Task TransferEnergy(long joules, long epoch)
        {
            try
            {
                long delta = await _gateway.ExchangeEnergyAsync(epoch, joules, _stop.Token).ConfigureAwait(false);
                _events.Enqueue(() =>
                {
                    _energyBusy = false;
                    if (!_online || epoch != _epoch) return;
                    if (joules < 0) _energy.Received(-joules, -delta);
                    _lastTransfer = delta == 0 ? "Team pool empty." :
                        $"{(delta > 0 ? "Sent" : "Received")} {Math.Abs(delta):N0} J";
                });
            }
            catch (Exception)
            {
                // Never retry or refund an ambiguous send. The server may have applied it.
                _events.Enqueue(() =>
                {
                    _energyBusy = false;
                    EnergyEnabled = false;
                    _owner.Notice("EnergyLink paused. Transfer unconfirmed. Re-enable in Settings.");
                });
            }
        }
    }
}
