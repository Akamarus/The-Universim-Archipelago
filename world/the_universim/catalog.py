from __future__ import annotations

import hashlib
import json
from functools import lru_cache
from importlib.resources import files
from typing import Any


@lru_cache(maxsize=2)
def catalog_bytes(rocket=False) -> bytes:
    return files(__package__).joinpath("data").joinpath("rocket.json" if rocket else "sync.json").read_bytes()


@lru_cache(maxsize=2)
def load_catalog(rocket=False) -> dict[str, Any]:
    return json.loads(catalog_bytes(rocket))


def catalog_sha256(rocket=False) -> str:
    canonical = json.dumps(
        load_catalog(rocket),
        ensure_ascii=False,
        separators=(",", ":"),
        sort_keys=True,
    ).encode("utf-8")
    return hashlib.sha256(canonical).hexdigest()


def addressable_items(rocket=False) -> list[dict[str, Any]]:
    return [entry for entry in load_catalog(rocket)["items"] if entry["kind"] == "addressable"]


def event_items(rocket=False) -> list[dict[str, Any]]:
    return [entry for entry in load_catalog(rocket)["items"] if entry["kind"] == "event"]


def addressable_locations(rocket=False) -> list[dict[str, Any]]:
    return [entry for entry in load_catalog(rocket)["locations"] if entry["kind"] == "addressable"]


def event_locations(rocket=False) -> list[dict[str, Any]]:
    return [entry for entry in load_catalog(rocket)["locations"] if entry["kind"] == "event"]


def item_name_for_capability(capability: str) -> str:
    matches = [entry["ap_name"] for entry in addressable_items(True) if entry["capability"] == capability]
    if len(matches) != 1:
        raise ValueError(f"Expected one item for capability {capability!r}; found {len(matches)}")
    return matches[0]


