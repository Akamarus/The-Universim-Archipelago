"""Local check dependencies for Universal Tracker only. Never used during fill."""
import json
from importlib.resources import files
from functools import lru_cache

from .catalog import addressable_locations


@lru_cache(maxsize=2)
def dependencies(rocket):
    raw = json.loads(files(__package__).joinpath("data").joinpath("tracker.json").read_text(encoding="utf8"))
    entries = addressable_locations(rocket)
    ids = {e["ap_name"]: e["id"] for e in entries}
    research = {e["ap_name"]: "reward." + str(e["id"]) for e in entries if e["category"] == "research"}
    result = {}
    medieval = {"CementFactory", "CouriersHut", "LumberMill", "CattleFarm",
                "PoliceStation", "Garage", "Barracks", "MovieTheatre"}
    modern = {"SteelFactory", "ElectronicComponentsFactory", "FuelFactory", "PlasticFactory",
              "ChemicalFactory", "Airport", "DroneFactory", "Observatory", "Cosmodrome"}
    for e in entries:
        rule = raw.get(e["ap_name"], [])
        required = list(rule if isinstance(rule, list) else rule["all"])
        alternatives = [] if isinstance(rule, list) else rule["any"]
        if e["category"] != "research":
            # The AP rule already tests ownership. Retain all physical prerequisites.
            required = [n for n in required if n not in research or research[n] not in e["requires"]]
        if rocket and e["category"] == "building":
            if e["game_id"] in medieval:
                required.append("Tudor Architecture")
            elif e["game_id"] in modern:
                required.append("Industrialisation")
        if e["category"] == "research" and e["era"] != "stone":
            required.append("First Generator Output")
            if e["era"] in ("modern", "space"):
                required.append("Produce 1 Cement")
            if e["era"] == "space":
                required.append("Produce 1 Plastic")
        if e["game_id"].startswith("Glass:"):
            required.extend(["Build School", "Produce 1 Gas"])
        if e["category"] == "production":
            resource, number = e["game_id"].split(":")
            for source in {"Steel": ["Gas","Iron"], "Cement": ["Oil","Brick"],
                           "Electronics": ["Gas","Oil","Iron"], "Fuel": ["Oil","Gas"],
                           "Chemicals": ["Oil","Gas"], "Plastic": ["Oil","Gas"]}.get(resource, []):
                required.append("Produce 1 " + source)
            if number != "1":
                required.append("Produce 1 " + {"Planks":"Plank","Bricks":"Brick"}.get(resource,resource))
        result[e["id"]] = ({ids[k] for k in required if k in ids},
                            {ids[k] for k in alternatives if k in ids})
    return result


def visible(rocket, address, missing):
    required, alternatives = dependencies(rocket).get(address, (set(), set()))
    return required.isdisjoint(missing) and (not alternatives or not alternatives.issubset(missing))
