using TheUniversim.Archipelago.Plugin.Hooks;
using Game.Research;
using UnityEngine;
using System.Collections.Concurrent;
using BepInEx.Configuration;
using TheUniversim.Archipelago.Core.Connection;
using TheUniversim.Archipelago.Core.Progression;


namespace TheUniversim.Archipelago.Plugin.Bootstrap;

internal sealed partial class ClientCompositionRoot
{
    private PlaySession? _play;

    private void ConfigureSession(ConfigFile config)
    {
        ConfigurePreferences(config);
        var host = config.Bind("AP", "Host", "127.0.0.1", "Hostname only").Value;
        var port = config.Bind("AP", "Port", 38281, "Room port").Value;
        var tls = config.Bind("AP", "TLS", false, "Enable for wss").Value;
        var slot = config.Bind("AP", "Slot", "Player", "Player name").Value;
        _seed = config.Bind("AP", "SyncSeed", "", "Expected seed name").Value;
        _address=(tls?"wss://":"ws://")+host+":"+port;
        _defaultAddress=_address;
        _slotName=slot;
        _password=Environment.GetEnvironmentVariable("UNIVERSIM_AP_PASSWORD")??"";
    }

    private bool _show;
    private float _until;
    private string _toast="";
    private readonly Queue<string> _notices=new Queue<string>();
    private GUIStyle? _body, _heading;
    private void Notice(string message)
    {
        _toast=message;
        _until=Time.realtimeSinceStartup+_noticeSeconds.Value;
    }

    private void DrawCard(float x,float y,float width,string title,string body)
    {
        _body ??= new GUIStyle(GUI.skin.label){fontSize=_large.Value?16:14,wordWrap=true,richText=false,alignment=TextAnchor.UpperLeft};
        _heading ??= new GUIStyle(_body){fontStyle=FontStyle.Bold};
        _body.normal.textColor=Color.white;
        _heading.normal.textColor=Color.white;
        var label=new GUIContent(body);
        float height=_body.CalcHeight(label,width-28)+48;
        Color saved=GUI.color;
        GUI.color=new Color(.045f,.085f,.13f,.96f);
        GUI.DrawTexture(new Rect(x,y,width,height),Texture2D.whiteTexture);
        GUI.color=new Color(.35f,.91f,.81f,1);
        GUI.DrawTexture(new Rect(x,y,3,height),Texture2D.whiteTexture);
        GUI.Label(new Rect(x+14,y+9,width-24,24),title,_heading);
        GUI.color=Color.white;
        GUI.Label(new Rect(x+14,y+33,width-28,height-34),label,_body);
        GUI.color=saved;
    }

    internal void Draw()
    {
        if(_settingsOpen) { DrawPreferences(); return; }
        if(!_worldEpoch.IsActive || _loginOpen) { DrawLogin(); return; }
        float width=Math.Min(_large.Value?490:420,Screen.width-32);
        float left=_right.Value ? Screen.width-width-16 : 16;
        float other=_right.Value ? 16 : Screen.width-width-16;
        if(_show && _play!=null)
            DrawCard(left,55,width,$"AP   {Key(3)} hide   {Key(4)} tabs   {Key(0)} settings",_play.Panel);
        if(ResearchHooks.Rules?.InvasionPromptActive(Time.realtimeSinceStartup)==true)
        {
            DrawCard(other,55,width,"ALIEN INVASION WARNING",
                "Plastic research can trigger a forced Nugget collection. Make a separate save first. Select Plastic again within 15 seconds to queue it.");
            return;
        }
        if(Time.realtimeSinceStartup<_until && (!_show || Screen.width>width*2+50))
            DrawCard(other,55,width,"ARCHIPELAGO"+(_play==null?"":"     "+Key(3)+" details"),_toast);
    }

    private void StopSession()
    {
        _until=0; _notices.Clear();
        _play?.Dispose();
        _play = null;
        ResearchHooks.Rules = null;
        ResearchHooks.Rates = null;
    }

    private void TickSession()
    {
        if(!_worldEpoch.IsActive) { _play?.Tick(); return; }
        if (Pressed(0) || (_settingsOpen && Input.GetKeyDown(KeyCode.Escape)))
            _settingsOpen=!_settingsOpen;
        if (_settingsOpen) { _play?.Tick(); return; }
        if (Pressed(2))
        {
            if(_play!=null) {
                _play.Dispose();
                _play=null;
                _show=false;
                Notice($"Disconnected. AP locks stay active. {Key(2)} opens login.");
            }
            else _loginOpen=!_loginOpen;
        }
        if(_loginOpen){ _play?.Tick(); return; }
        if(Pressed(3) && _play!=null)
        {
            _show=!_show;
            if(_show) _play.Overview();
        }
        if(Pressed(4) && _play!=null)
        {
            if(!_show) _play.Overview();
            _show=true;
            _play.NextPage();
        }
        if(_show && _play!=null)
        {
            if(Pressed(1)) _play.ToggleSupplyMode();
            if(Pressed(6)) _play.Move(1);
            if(Pressed(5)) _play.Move(-1);
        }
        _play?.Tick();
        if(_notices.Count>0 && Time.realtimeSinceStartup>=_until) Notice(_notices.Dequeue());
    }

    // Every activation owns its callbacks. Old network events cannot enter another world.
    private sealed partial class PlaySession : IDisposable
    {
        private readonly ClientCompositionRoot _owner;
        private readonly ConcurrentQueue<Action> _events = new ConcurrentQueue<Action>();
        private readonly LocalGateway _gateway;
        private readonly CancellationTokenSource _stop = new CancellationTokenSource();
        private readonly HashSet<long> _checked = new HashSet<long>();
        private HashSet<string>? _standing;
        private bool _online, _goal;
        private DateTime _next;
        private Task? _sending;
        private long _epoch;
        private SyncRules _rules;
        internal TheUniversim.Archipelago.Core.Catalog.CatalogDocument ActiveCatalog => _rules.Catalog;
        private string _state="Connecting";
        private ActivityFeed _feed;
        private readonly string _slot;
        private string _lastItem="No new activity yet";
        private bool _connectedOnce;
        private DateTime _retryChecks;
        internal string Panel="Connecting...";
        private void Refresh()
        {
            if(!_owner._worldEpoch.IsActive || ResearchHooks.Rules!=_rules) return;
            var rc=ResearchController.Instance;
            if(rc==null) return;
            try
            {
                ResearchHooks.CheckSavedQueue(rc);
                foreach(var perk in rc.Perks)
                {
                    if(perk?.Config==null) continue;
                    // A pre-patch save can cache the previous insufficient-points state.
                    // SetEnabled rechecks the native tree and resource prerequisites.
                    if((perk.Config.DiscoveryPoints>0 || ResearchHooks.IsEnergyChoice(perk) || ResearchHooks.AntennaGate(perk))
                        && !perk.Completed && !perk.Disabled && !perk.Queued)
                        perk.SetEnabled(true);
                    perk.perkUIItem?.UpdatePerkState();
                }
                // Deliver refreshes building locks once per inventory change.
            }
            catch(Exception ex) { _owner._log.LogWarning("Refresh the research or construction menu. "+ex.Message); }
        }

        private void Capture()
        {
            var settlement=Game.Planet.PlanetInfo.Instance?.PlanetActor?.SettlementController;
            _gasStatus="";
            var progress=_owner._lastProgress;
            _standing=null;
            if(settlement==null || progress==null) return;
            if (_rules.Rocket)
            {
                ReceiveRewards();
                var stage=(_rules.Powered, _rules.CementMade, _rules.PlasticMade);
                if (stage!=_lastStage) { _lastStage=stage; Refresh(); }
            }
            var built=settlement.Buildings.Where(b=>b!=null && b.IsFinished && !b.IsDestroyed)
                .Select(b=>b.GetBuildingType().ToString()).ToArray();
            // Show one real plant. Never combine fuel at one with staff at another.
            var gas=settlement.Buildings.OfType<Game.Actors.Urban.Buildings.GasPlantActor>()
                .Where(b=>b.IsFinished && !b.IsDestroyed).OrderByDescending(b=>b.IsWorking)
                .ThenByDescending(b=>b.IsActive && !b.WaterShortage && b.HasAssignedNuggets)
                .ThenByDescending(b=>b.GasQuantity).FirstOrDefault();
            if(gas!=null)
            {
                const Game.Configs.ResourceConfig.ResourceType fuel=Game.Configs.ResourceConfig.ResourceType.Gas;
                _gasStatus="\nGas plant   /   "+TrackerRequirements.GasStatus(gas.IsActive,!gas.WaterShortage,
                    gas.GetResourceOfType(fuel)?.AvailableQuantity??0,gas.GetStats().GetConsumedAmount(fuel),
                    gas.HasAssignedNuggets,gas.IsWorking);
            }
            _standing=new HashSet<string>(built);
            if (_rules.Rocket)
            {
                _research=new HashSet<string>(progress.CompletedResearchIds.Select(k=>k.Trim()));
                CaptureCargo(settlement);
            }
            _rules.Observe(progress.CompletedResearchIds,built,settlement.Nuggets.Count);
            if (_rules.Rocket)
                foreach(var b in settlement.Buildings)
                    if(b!=null && b.IsFinished && !b.IsDestroyed && b.Level>0)
                        _rules.ObserveMilestone("Upgrade"+b.GetBuildingType(),b.Level);
            _rules.ObserveMilestone("Buildings",built.Length);
            _rules.ObserveMilestone("Adults",settlement.AdultNuggetsCount);
            _rules.ObserveMilestone("Trees",settlement.TotalTreesChopped);
            var faith=Game.Faith.FaithController.Instance;
            if(faith!=null) _rules.ObserveMilestone("Believers",faith.BelieversCount);
            _rules.ObserveOutput(Game.Planet.PlanetInfo.Instance?.PlanetActor?.ElectricityController?.ActualOutput??0);
        }

        private int _tab,_page;
        internal void ToggleSupplyMode()
        {
            if (!_rules.Rocket) return;
            _rules.ToggleSupplyMode();
            _owner._basic.Value=_rules.BasicSupplyMode;
            _owner.Notice((_rules.BasicSupplyMode ? "Basic" : "Normal")+" supplies and housing. Reopen construction.");
            Render();
        }

        internal void Overview()
        {
            _tab=0;
            _page=0;
            if(_online) Render();
        }
        internal void NextPage()
        {
            _tab=(_tab+1)%(_rules.Rocket?6:5);
            _page=0;
            if(_online) Render();
        }
        internal void Move(int offset)
        {
            _page=Math.Max(0,_page+offset);
            if(_online) Render();
        }

        private string Missing(TheUniversim.Archipelago.Core.Catalog.CatalogLocation loc)
        {
            var needs=TrackerRequirements.Missing(_rules,loc);
            if(loc.Category=="research")
            {
                string stage=_rules.StageRequirement(loc.GameId!);
                return stage.Length==0 ? "Follow the research tree" : stage;
            }
            if(_rules.Rocket && loc.Category=="building")
            {
                var detail=TrackerRequirements.SiteNeeds(loc.GameId!,_research,_stock);
                if(detail.Length!=0) needs.Add(detail);
            }
            if(loc.GameId=="Generated:1") return "Generate electricity from a working plant";
            if(loc.GameId?.StartsWith("Upgrade")==true && needs.Count==0) return "Finish a building at this upgrade level or higher";
            if(loc.Category=="production" && needs.Count==0)
                return ResearchHooks.Progress(loc.GameId!);
            if(loc.GameId=="GasPowerPlant" && needs.Count==0) return "Build ready. " + TrackerRequirements.GasHelp;
            if(needs.Count==0) return "AP ready";
            return string.Join(", ",needs.Distinct());
        }

        private (bool,bool,bool) _lastStage;
        private HashSet<string> _research=new();
        private IReadOnlyDictionary<string,int> _stock=new Dictionary<string,int>();
        private string _nextStep="";
        private bool _warned;
        private string _cargo="";
        private string _cargoPage="";
        private void CaptureCargo(Game.Planet.SettlementController settlement)
        {
            var stocks=settlement.TotalResourceCounts.ToDictionary(x=>x.Key.ToString(),x=>x.Value);
            _cargo="\nPopulation "+settlement.Nuggets.Count+"   /   Adults "+settlement.AdultNuggetsCount+
                "   /   Educated "+settlement.Nuggets.Citizens.Count(c=>c.IsAdult && c.IsAlive &&
                    c.EducationLevel==Game.Actors.Pawns.EducationLevelType.EDUCATED);
            _stock=stocks;
            _cargoPage=TrackerRequirements.CargoPanel(stocks);
            _nextStep=TrackerRequirements.NextStep(_rules,_research,_standing!,stocks,ResearchHooks.ProducedTotal);
            if (_rules.WarnBeforeInvasion && !_warned && TrackerRequirements.InvasionRisk(_research))
            {
                _warned=true;
                _owner.Notice("Save before researching Plastic. It can trigger the alien invasion and forced Nugget collection.");
                _owner._until=Time.realtimeSinceStartup+12;
            }
        }

        private string _gasStatus = "";

        private void Render()
        {
            var inv=_rules.Inventory;
            int total=_rules.Catalog.AddressableLocationIds.Count;
            int pending=_rules.Reached.Except(_checked).Count();
            var header=$"{_slot}   /   {_state}   /   {_checked.Count} of {total} checked"+
                (pending>0?$"   /   {pending} pending":"")+"\n\n";
            if (_rules.Rocket)
                header+=$"{_owner.Key(1)} supplies and housing   /   "+(_rules.BasicSupplyMode ? "BASIC" : "Normal")+"\n";
            if (_tab==5)
            {
                var supplies=TrackerRequirements.MissingSupplies(_rules).Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries);
                int cargoPages=(supplies.Length+9)/10;
                _page=Math.Min(_page,cargoPages);
                Panel=header+(_page==0 ? _cargoPage : "MISSING LAUNCH ITEMS\n"+
                    string.Join("\n",supplies.Skip((_page-1)*10).Take(10)))+
                    (cargoPages>0 ? $"\nPage {_page+1}/{cargoPages+1}   /   {_owner.Key(5)} / {_owner.Key(6)}" : "\nAll launch items received.");
                return;
            }
            if(_tab!=0)
            {
                var recent=_tab==1;
                var title=_tab==4 ? "RECEIVED REWARDS" : recent ? "RECENT" : _tab==2 ? "MISSING" : "CHECKED";
                var rows=_tab==4 ? _rules.Catalog.Items.Where(i=>i.Capability!=null && inv.Contains(i.Capability))
                    .Select(i=>i.ApName).ToArray() : recent ? _feed.History.Reverse().ToArray() :
                    _rules.Catalog.Locations.Where(l=>l.Id.HasValue && _checked.Contains(l.Id.Value)==(_tab==3))
                    .Select(l=>l.ApName+(_tab==3?TrackerRequirements.BuildingStatus(l,_standing):_rules.HasCheck(l.ApName)?"  /  Pending":"  /  "+Missing(l))).ToArray();
                int size=_tab==2 ? 4 : 8;
                int pages=Math.Max(1,(rows.Length+size-1)/size);
                _page=Math.Min(_page,pages-1);
                Panel=header+title+"    "+(_page+1)+"/"+pages+$"    {_owner.Key(5)} / {_owner.Key(6)}\n\n"+
                    (rows.Length==0 ? "Nothing here yet." : string.Join("\n\n",rows.Skip(_page*size).Take(size)))+
                    (_tab==2?"\n\nGlass needs gas and an educated worker. AP ready still requires normal game conditions.":"");
                return;
            }
            if (_rules.Rocket)
            {
                Panel=header+_lastItem+"\n\n"+(_goal?"GOAL COMPLETE":_rules.Goal?"Rocket launched. Syncing...":
                    "GOAL   /   Launch First Colony Rocket\n"+_nextStep+"\n"+TrackerRequirements.GoalPanel(_rules)+_cargo+_gasStatus)+
                    $"\n\n{_owner.Key(4)} next tab   /   {_owner.Key(2)} disconnect";
                return;
            }
            string status=_goal?"GOAL COMPLETE":_rules.Goal?"Power generated. Syncing...":"GOAL   /   Generate Electricity";
            string route=_goal||_rules.Goal ? "" : "\n"+TrackerRequirements.GoalPanel(_rules)+_gasStatus+
                "\n\nRun a generator. Lightning alone cannot win.";
            Panel=header+_lastItem+"\n\n"+status+route+
                "\n\nChoose one energy type after Electricity. Later research is locked. Generator blueprints are independent."+
                $"\n\n{_owner.Key(2)} disconnect   /   {_owner.Key(4)} next tab";
        }

        public PlaySession(ClientCompositionRoot owner, ConnectionRequest request, string seed)
        {
            _owner = owner;
            _slot=ActivityFeed.Plain(request.Slot);
            _feed=new ActivityFeed(owner._catalog);
            _feed.Added+=line=>{ _lastItem=line; owner._log.LogMessage(line); };
            _rules=new SyncRules(owner._catalog);
            _gateway=new LocalGateway(Path.Combine(BepInEx.Paths.BepInExRootPath,"UniversimAP-040","UniversimAP.Host.exe"),seed);
            _gateway.StateChanged += state => _events.Enqueue(() =>
            {
                Failed=state.Phase==ConnectionPhase.AuthenticationFailed || state.Phase==ConnectionPhase.Disconnected;
                _epoch = state.SessionEpoch;
                _state=state.Phase.ToString();
                Panel=state.Phase==ConnectionPhase.Disconnected ? state.Error??"Disconnected" : _state+" "+state.Error;
                _online = state.Phase == ConnectionPhase.Authenticated;
                owner._log.LogMessage($"AP {state.Phase} {state.Error}");
                if (!_online || state.Login == null)
                {
                    if(state.Phase==ConnectionPhase.WaitingToReconnect)
                        Panel=_connectedOnce?"Connection lost. Retrying automatically.":"Server unavailable. Check the port. Retrying...";
                    else if(state.Phase==ConnectionPhase.AuthenticationFailed)
                        Panel=state.Error=="DifferentSeedOrSlot" ? "Wrong room or slot. Check SyncSeed and Slot." :
                              state.Error=="IncompatibleSlotData" ? "Incompatible world. Use the matching APWorld." :
                              "Login failed. Check slot and password. "+state.Error;
                    if(state.Phase!=ConnectionPhase.Connecting) owner.Notice(Panel);
                    return;
                }
                bool rocket=state.Login.SlotData.TryGetValue("rocket_goal",out var mode) && mode.ToString()=="1";
                if (!_connectedOnce && rocket)
                {
                    _rules=new SyncRules(SyncRules.Load(true));
                    _feed=new ActivityFeed(_rules.Catalog);
                    _feed.Added+=line=>{ _lastItem=line; owner._log.LogMessage(line); };
                }
                var identity=state.Login.ServerIdentity;
                _rules.BindSlot(identity.SeedName,identity.Team,identity.Slot);
                _state="Connected";
                _feed.Restore(state.Login.ServerIdentity.Slot,state.Login.CheckedLocations,state.Login.Inventory);
                _lastItem=$"{state.Login.Inventory.Items.Count} items in inventory";
                owner._notices.Clear();
                owner.Notice((_connectedOnce?"Reconnected":"Connected")+" as "+_slot+
                    $"  |  {state.Login.CheckedLocations.Count} checks, {state.Login.Inventory.Items.Count} items");
                ConfigureEnergy(state.Login.SlotData);
                _connectedOnce=true;
                _checked.Clear();
                _checked.UnionWith(state.Login.CheckedLocations);
                _rules.Restore(_checked);
                try { _rates=new SyncRates(state.Login.SlotData); }
                catch(Exception ex) { _online=false; Failed=true; Panel=ex.Message; return; }
                Apply(state.Login.Inventory);
                Bind();
                owner._loginOpen=false;
                _retryChecks = DateTime.MinValue;
                _next = DateTime.MinValue;
            });
            _gateway.InventoryChanged += items => _events.Enqueue(() => { if (_online) Apply(items); });
            _gateway.SentToPlayer += (id,item,name)=>_events.Enqueue(()=>_feed.Sent(id,item,name));
            _gateway.CheckedLocationsChanged += ids => _events.Enqueue(() =>
            {
                if(!_online) return;
                _checked.UnionWith(ids);
                _feed.Confirm(ids,Time.realtimeSinceStartup);
                _retryChecks=DateTime.MinValue;
            });
            _gateway.Start(request);
        }

        private SyncRates? _rates;
        internal string Status=>_online ? $"Connected as {_slot}   /   {_checked.Count} of {_rules.Catalog.AddressableLocationIds.Count} checks" : Panel;
        internal string PacingName=>_rates?.Preset??"Room";
        internal string PacingSummary=>_rates?.Describe(_rules.Inventory,_rules.Recovering)
            ?? "Connect to see the pacing set by your room.";
        internal void ApplyPreferences()
        {
            _rules.WarnBeforeInvasion=_owner._warn.Value;
            if (_rules.Rocket && _rules.BasicSupplyMode!=_owner._basic.Value) _rules.ToggleSupplyMode();
        }
        internal bool Online=>_online;
        internal bool Failed { get; private set; }
        internal void Bind()
        {
            if(!_owner._worldEpoch.IsActive || _rates==null) return;
            ApplyPreferences();
            ResearchHooks.Rules=_rules;
            ResearchHooks.Rates=_rates;
            ReceiveRewards();
            Refresh();
            _owner.Notice(Status+"   /   "+_owner.Key(3)+" tracker");
        }

        private void ReceiveRewards()
        {
            ResearchHooks.Deliver(ResearchController.Instance, text=>_owner._log.LogWarning(text));
        }

        private void Apply(ReceivedItemsSnapshot items)
        {
            var caps = CapabilitySet.FromInventory(_rules.Catalog, InventorySnapshot.FromReceivedItems(items));
            _feed.Receive(items,_gateway.PlayerName,Time.realtimeSinceStartup);
            _rules.Replace(caps);
            if(ResearchHooks.Rules==_rules) ReceiveRewards();
            Refresh();
            Render();
        }

        public void Tick()
        {
            while (_events.TryDequeue(out var action)) action();
            var notice=_feed.Flush(Time.realtimeSinceStartup);
            if(notice!=null && _owner._activity.Value)
            {
                if(_owner._notices.Count>=3)
                {
                    _owner._notices.Clear();
                    _owner._notices.Enqueue($"More activity in Recent. Press {_owner.Key(4)} to review.");
                }
                _owner._notices.Enqueue(notice);
                if(_owner._toast.StartsWith("Connected as ") || _owner._toast.StartsWith("Reconnected as "))
                    _owner._until=0;
                if(_online) Render();
            }
            if (!_owner._worldEpoch.IsActive || ResearchHooks.Rates==null || DateTime.UtcNow < _next || _sending?.IsCompleted == false) return;
            _next = DateTime.UtcNow.AddSeconds(1);
            Capture();
            if(!_online) return;
            if (EnergyEnabled)
            {
                try { TickEnergy(); }
                catch (Exception ex)
                {
                    EnergyEnabled = false;
                    _owner.Notice("EnergyLink stopped. Check the client log.");
                    _owner._log.LogWarning("EnergyLink stopped: " + ex.Message);
                }
            }
            Render();
            var pending = _rules.Reached.Except(_checked).ToArray();
            bool goal = !_goal && _rules.Goal;
            if ((pending.Length>0 && DateTime.UtcNow>=_retryChecks) || goal)
            {
                _retryChecks=DateTime.UtcNow.AddSeconds(5);
                _sending=Send(pending,goal,_epoch);
            }
        }

        private async Task Send(long[] ids, bool goal, long epoch)
        {
            try
            {
                if (ids.Length > 0)
                {
                    await _gateway.SubmitLocationsAsync(ids, _stop.Token).ConfigureAwait(false);
                    _events.Enqueue(() => _owner._log.LogDebug($"Submitted {ids.Length} check(s)."));
                }
                if (!goal) return;
                await _gateway.SetGoalCompletedAsync(_stop.Token).ConfigureAwait(false);
                _events.Enqueue(() =>
                {
                    if (_epoch != epoch) return;
                    if(!_goal) _owner.Notice("Goal complete! "+_rules.GoalName);
                    _goal = true;
                    _owner._log.LogMessage("AP goal sent. "+_rules.GoalName+" complete.");
                });
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { _events.Enqueue(() => _owner._log.LogWarning("AP send failed: " + ex.Message)); }
        }

        public void Dispose()
        {
            _stop.Cancel();

            _gateway.Dispose();
            _stop.Dispose();
        }
    }
}




