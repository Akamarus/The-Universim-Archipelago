from .bases import TheUniversimTestBase
from ..catalog import addressable_locations, addressable_items
from ..rules import requirements

class SharedOpeningMixin:
    def test_energy_link_defaults_on_independent_of_pacing(self):
        from ..options import EnergyLink, Pacing
        self.assertEqual(self.world.fill_slot_data()["energy_link"], 1)
        for mode in ("standard", "sync", "custom"):
            self.world.options.pacing = Pacing.from_any(mode)
            for enabled in (False, True):
                self.world.options.energy_link = EnergyLink.from_any(enabled)
                slot = self.world.fill_slot_data()
                self.assertEqual(slot["energy_link"], int(enabled))
                self.assertEqual(slot["pacing"], self.world.options.pacing.value)

    def test_no_checks_needed_for_water(self):
        from BaseClasses import CollectionState
        state = CollectionState(self.multiworld)
        for item, check in [("Water Pump Blueprint", "Build Water Pump"), ("Well Blueprint", "Build Well")]:
            self.assertTrue(state.has(item, self.player))
            self.assertTrue(self.multiworld.get_location(check, self.player).can_reach(state))
            self.assertEqual(1, sum(i.name == item for i in self.multiworld.precollected_items[self.player]))
            self.assertFalse(any(i.name == item for i in self.multiworld.itempool))

    def test_lightning_is_starting_defence(self):
        lightning = "Creator Power - Lightning"
        self.assertEqual(sum(i.name == lightning for i in self.multiworld.precollected_items[self.player]), 1)
        self.assertFalse(any(i.name == lightning for i in self.multiworld.itempool))
        self.assertEqual(len(self.multiworld.itempool), len(addressable_locations(self.world.rocket)))

    def test_shared_early(self):
        from ..items import EARLY, ROCKET_EARLY
        expected = EARLY + (ROCKET_EARLY if self.world.rocket else ())
        self.assertEqual(dict.fromkeys(expected, 1), self.multiworld.early_items[self.player])
        self.assertFalse(self.multiworld.local_early_items[self.player])
        for name in expected:
            self.assertEqual(sum(i.name == name for i in self.multiworld.itempool), 1)


class TestSyncGeneration(SharedOpeningMixin, TheUniversimTestBase):
    options = {"goal": 0}
    def test_resolved_presets_and_legacy_overrides(self):
        from ..options import Pacing, RATES, STANDARD, SYNC
        options = self.world.options
        self.assertEqual(len(RATES), 11)
        def verify(mode, expected):
            slot = self.world.fill_slot_data()
            self.assertEqual(slot["pacing"], mode)
            self.assertEqual({k:slot[k] for k in RATES}, expected)
        verify(0, STANDARD)
        options.pacing = Pacing.from_any("sync")
        verify(1, {**STANDARD, "refining":500, "extraction":300, "decay":25})
        options.refining.value = 720
        verify(1, SYNC)
        options.pacing = Pacing.from_any("custom")
        options.decay.value = 0
        verify(2, {**STANDARD, "refining":720, "decay":0})
        options.pacing = Pacing.from_any("standard")
        verify(2, {**STANDARD, "refining":720, "decay":0})

    def test_distinct_rate_options(self):
        from ..options import TheUniversimOptions, RATES
        types = TheUniversimOptions.type_hints
        self.assertEqual(len({types[name] for name in RATES}), len(RATES))
        for name in ("gathering", "refining", "maturation", "faith"):
            option = types[name]
            self.assertEqual((option.range_start, option.default, option.range_end), (25, 300, 1000))

    def test_extraction_defaults_to_vanilla(self):
        self.assertEqual(self.world.fill_slot_data()["extraction"], 100)

    def test_late_growth_excludes_progression(self):
        from BaseClasses import LocationProgressType
        for count in (30, 35, 40, 45, 50):
            loc = self.multiworld.get_location(f"Reach {count} Nuggets", self.player)
            self.assertEqual(loc.progress_type == LocationProgressType.EXCLUDED, count >= 40)

    def test_balanced_sync_world(self):
        self.assertEqual(len(addressable_locations()),126)
        self.assertEqual(sum(i["pool_count"] for i in addressable_items()),126)
        self.assertEqual(len(self.multiworld.itempool),126)
        self.assertEqual(sum(loc.locked for loc in self.multiworld.get_locations() if loc.address is not None),0)

    def test_opening(self):
        starter = "Primitive Tools - Gathering and Resources"
        self.assertEqual(sum(i.name == starter for i in self.multiworld.precollected_items[self.player]), 1)
        self.assertFalse(any(i.name == starter for i in self.multiworld.itempool))
        self.assertFalse(self.multiworld.get_location("Primitive Tools", self.player).locked and
                         self.multiworld.get_location("Primitive Tools", self.player).item.name == starter)

    def test_iron_dependency(self):
        mine=next(i for i in addressable_locations() if i["game_id"]=="StoneMine")
        self.assertIn("Metal Mine and Pump Upgrade",requirements(mine))

    def test_reward_coverage(self):
        research = [l for l in addressable_locations() if l["category"] == "research"]
        rewards = [i for i in addressable_items() if i["capability"].startswith("reward.")]
        self.assertEqual(58, len(research))
        self.assertEqual({f"reward.{l['id']}" for l in research}, {i["capability"] for i in rewards})
        self.assertTrue(all(i["pool_count"] == 1 for i in rewards))
        pier = next(l for l in addressable_locations() if l["game_id"] == "FisherPier")
        self.assertIn("Fishing Pier Blueprint", requirements(pier))

    def test_glass_requires_educated_workers_and_gas(self):
        from ..catalog import load_catalog
        needs = {loc["ap_name"]: requirements(loc) for loc in load_catalog()["locations"]}
        for item in ("School Blueprint", "Gas Mine and Gas"):
            for name in ("Produce 1 Glass", "Produce 3 Glass", "Build Battery", "Build Gas Power Plant",
                         "Build Courier Hut", "Build Lumber Mill", "Build Cattle Farm"):
                self.assertEqual(needs[name].get(item), 1, name)
            for name in ("Build Glass Factory", "Build Wind Turbine", "Build Kinetic Generator", "Generate Electricity"):
                self.assertNotIn(item, needs[name], name)

    def test_electricity_routes(self):
        from BaseClasses import CollectionState
        player = self.player
        goal = self.multiworld.get_location("Generate Electricity", player)
        supply = {"School Blueprint", "Gas Mine and Gas", "Glass Factory and Glass"}
        plants = {"Wind Turbine Blueprint", "Kinetic Generator Blueprint", "Gas Power Plant Blueprint"}

        def can_win(missing):
            state = CollectionState(self.multiworld)
            for item in addressable_items():
                if item["ap_name"] not in missing:
                    state.collect(self.world.create_item(item["ap_name"]), True)
            return goal.can_reach(state)

        for item in ("School Blueprint", "Gas Mine and Gas"):
            self.assertFalse(can_win({"Wind Turbine Blueprint", "Kinetic Generator Blueprint", item}))
        self.assertFalse(can_win(plants))
        self.assertFalse(can_win({"Battery and Electricity"}))
        self.assertFalse(can_win({"Metal Mine and Pump Upgrade"}))
        for plant in plants:
            others = plants - {plant}
            self.assertTrue(can_win(others))
            self.assertEqual(can_win(others | supply), plant != "Gas Power Plant Blueprint")

    def test_slot_settings(self):
        slot=self.multiworld.worlds[self.player].fill_slot_data()
        self.assertEqual(slot["goal"],"generate_electricity")
        self.assertEqual(slot["research_percent"],10)
        self.assertEqual(slot["research_cap"],20)

class TestLaunch(SharedOpeningMixin, TheUniversimTestBase):
    options = {"goal": 1}

    def test_shared_rocket_opening(self):
        from BaseClasses import CollectionState
        state = CollectionState(self.multiworld)
        locations = [l for l in self.multiworld.get_locations(self.player) if l.address]
        opening = {l.name for l in locations if l.can_reach(state)}
        self.assertEqual(len(opening), 37)
        self.assertIn("Heauge Mahscles", opening)
        later = {e["ap_name"] for e in addressable_locations(True)
                 if e["category"] == "research" and e["era"] == "stone"
                 and e["id"] > self.world.location_name_to_id["Heauge Mahscles"]}
        self.assertEqual(len(later), 26)
        self.assertTrue(later.isdisjoint(opening))
        state.collect(self.world.create_item("Engineers Hut and Tools"), True)
        self.assertTrue(later <= {l.name for l in locations if l.can_reach(state)})

    def test_rocket_catalog(self):
        from ..catalog import catalog_sha256
        slot = self.world.fill_slot_data()
        self.assertEqual((slot["goal"], slot["rocket_goal"], slot["catalog_sha256"]),
                         ("launch_rocket", 1, catalog_sha256(True)))
        self.assertEqual(len(addressable_locations(True)), 316)
        self.assertEqual(len(self.multiworld.itempool), 316)
        self.assertEqual(addressable_locations(True)[:126], addressable_locations())
        self.assertEqual(len([l for l in addressable_locations(True) if l["category"] == "research"]), 168)
        names = {loc["ap_name"] for loc in addressable_locations(True)}
        self.assertFalse({"Aerodynamic Modelling","Motorized Running Wheel"} & names)
        self.assertTrue({"Produce 5 Steel","Produce 5 Electronics"} <= names)

    def test_every_launch_supply(self):
        from BaseClasses import CollectionState
        from ..catalog import event_locations
        goal = self.multiworld.get_location("Launch First Colony Rocket", self.player)
        plants = {"Wind Turbine Blueprint", "Kinetic Generator Blueprint", "Gas Power Plant Blueprint"}
        supply = set(requirements(event_locations(True)[0])) - {"Primitive Tools - Gathering and Resources", "Water Pump Blueprint", "Well Blueprint"}
        def ready(missing):
            state = CollectionState(self.multiworld)
            for name in (supply | plants) - missing:
                item = self.world.create_item(name)
                self.assertTrue(item.advancement, name)
                state.collect(item, True)
            return goal.can_reach(state)
        for name in supply:
            self.assertFalse(ready({name}), name)
        self.assertFalse(ready(plants))
        for name in plants:
            self.assertTrue(ready(plants - {name}))

    def test_optional_reward_restrictions(self):
        from ..catalog import addressable_locations
        for loc in addressable_locations(True):
            if loc["id"] >= 35273272 or loc["era"] == "space":
                check = self.multiworld.get_location(loc["ap_name"], self.player)
                self.assertFalse(check.item_rule(self.world.create_item("Steel Factory and Steel")))

    def test_upgrade_inputs_and_optional_checks(self):
        from ..tracker import dependencies
        entries = addressable_locations(True)
        needs = dependencies(True)
        electronics = self.world.location_name_to_id["Produce 1 Electronics"]
        affected = [e for e in entries if e["game_id"].startswith("Upgrade")
                    and electronics in needs[e["id"]][0]]
        self.assertEqual(len(affected), 8)
        for e in affected:
            self.assertIn("Electronics Factory and Electronics", requirements(e))
        for rocket in (False,True):
            rows=addressable_locations(rocket)
            self.assertTrue(all(e["id"] <= 35273336 and not e["game_id"].startswith("Quest") for e in rows))
            parks={e["game_id"] for e in rows if e["game_id"].startswith("Park_")}
            self.assertEqual(parks,{"Park_Medium"})

    def test_native_eras_and_leaner_milestones(self):
        locs = {e["ap_name"] for e in addressable_locations(True)}
        for name in ("Tudor Architecture", "Industrialisation"):
            self.assertIn(name, locs)
            self.assertNotIn("Technology - " + name, self.world.item_name_to_id)
        self.assertTrue({"Reach 100 Nuggets", "Produce 100 Steel", "Produce 20 Chemicals"} <= locs)
        self.assertFalse({"Reach 125 Nuggets", "Reach 150 Adult Nuggets", "Reach 150 Believers",
                          "Produce 200 Steel", "Produce 500 Steel", "Produce 150 Electronics"} & locs)
        self.assertNotIn("Steel Factory and Steel", self.multiworld.early_items[self.player])
        self.assertNotIn("Steel Factory and Steel", self.multiworld.local_early_items[self.player])
        self.assertNotIn("Steel Factory and Steel", self.world.options.local_items.value)

    def test_shared_rocket_blueprints(self):
        for name in ("Chemical Factory and Chemicals", "Observatory Blueprint", "Steel Factory and Steel"):
            self.assertEqual(sum(i.name == name and i.player == self.player
                                 for i in self.multiworld.itempool), 1)
            self.assertFalse(any(l.locked and l.item and l.item.name == name
                                 for l in self.multiworld.get_locations(self.player)))

    def test_optional_detours(self):
        from BaseClasses import LocationProgressType
        for name in ("Produce 250 Gas", "Build Drone Factory", "Produce 1 Fuel", "Reach 40 Nuggets"):
            self.assertEqual(self.multiworld.get_location(name, self.player).progress_type,
                             LocationProgressType.EXCLUDED)
