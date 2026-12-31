"""Schema and semantic validation for The Universim progression catalog."""

from __future__ import annotations

import json
from collections.abc import Iterable
from pathlib import Path
from typing import Any

from jsonschema import Draft202012Validator
from jsonschema.exceptions import ValidationError


DEFAULT_SCHEMA_PATH = Path(__file__).with_name("data") / "catalog.schema.json"


def validate_catalog_document(
    document: dict[str, Any],
    schema_path: Path = DEFAULT_SCHEMA_PATH,
) -> list[str]:
    schema = json.loads(schema_path.read_text(encoding="utf-8"))
    validator = Draft202012Validator(schema)
    errors = [
        _format_schema_error(error)
        for root_error in validator.iter_errors(document)
        for error in _leaf_errors(root_error)
    ]

    items = document.get("items", [])
    locations = document.get("locations", [])
    errors.extend(_duplicate_name_errors("item", items))
    errors.extend(_duplicate_name_errors("location", locations))
    errors.extend(_duplicate_id_errors(items, locations))

    capabilities = set(document.get("capabilities", []))
    for item in items:
        if item.get("kind") == "event" and item.get("id") is not None:
            errors.append(f"event id must be null: item {item.get('ap_name')!r}")
        capability = item.get("capability")
        if item.get("kind") == "addressable" and capability not in capabilities:
            errors.append(
                f"undefined capability {capability!r} on item {item.get('ap_name')!r}"
            )

    for location in locations:
        if location.get("kind") == "event" and location.get("id") is not None:
            errors.append(f"event id must be null: location {location.get('ap_name')!r}")
        for capability in location.get("requires", []):
            if capability not in capabilities:
                errors.append(
                    f"undefined capability {capability!r} required by location "
                    f"{location.get('ap_name')!r}"
                )

    return sorted(set(errors))


def addressable_mappings(document: dict[str, Any]) -> dict[str, dict[str, int]]:
    return {
        "items": {
            entry["ap_name"]: entry["id"]
            for entry in document.get("items", [])
            if entry.get("kind") == "addressable" and isinstance(entry.get("id"), int)
        },
        "locations": {
            entry["ap_name"]: entry["id"]
            for entry in document.get("locations", [])
            if entry.get("kind") == "addressable" and isinstance(entry.get("id"), int)
        },
    }


def _leaf_errors(error: ValidationError) -> Iterable[ValidationError]:
    if not error.context:
        yield error
        return

    for child in error.context:
        yield from _leaf_errors(child)


def _format_schema_error(error: ValidationError) -> str:
    path = ".".join(str(part) for part in error.absolute_path)
    return f"{path or '<root>'}: {error.message}"


def _duplicate_name_errors(kind: str, entries: list[dict[str, Any]]) -> list[str]:
    seen: set[str] = set()
    errors: list[str] = []
    for entry in entries:
        name = entry.get("ap_name")
        if not isinstance(name, str):
            continue
        if name in seen:
            errors.append(f"duplicate {kind} name: {name!r}")
        seen.add(name)
    return errors


def _duplicate_id_errors(
    items: list[dict[str, Any]],
    locations: list[dict[str, Any]],
) -> list[str]:
    seen: dict[int, str] = {}
    errors: list[str] = []
    for entry in [*items, *locations]:
        numeric_id = entry.get("id")
        if not isinstance(numeric_id, int):
            continue
        name = str(entry.get("ap_name"))
        if numeric_id in seen:
            errors.append(
                f"duplicate numeric id {numeric_id}: {seen[numeric_id]!r} and {name!r}"
            )
        else:
            seen[numeric_id] = name
    return errors
