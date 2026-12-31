#!/usr/bin/env python3
"""Validate the canonical The Universim item/location catalog."""

from __future__ import annotations

import argparse
import json
import pathlib
import sys


REPOSITORY_ROOT = pathlib.Path(__file__).resolve().parents[1]
WORLD_DIRECTORY = REPOSITORY_ROOT / "world" / "the_universim"
sys.path.insert(0, str(WORLD_DIRECTORY))

from catalog_validation import (  # noqa: E402
    DEFAULT_SCHEMA_PATH,
    addressable_mappings,
    validate_catalog_document,
)


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--catalog", required=True, type=pathlib.Path)
    parser.add_argument("--schema", type=pathlib.Path, default=DEFAULT_SCHEMA_PATH)
    arguments = parser.parse_args(argv)

    document = json.loads(arguments.catalog.read_text(encoding="utf-8"))
    errors = validate_catalog_document(document, arguments.schema)
    if errors:
        for error in errors:
            print(error, file=sys.stderr)
        return 1

    mappings = addressable_mappings(document)
    print(
        "Catalog valid: "
        f"{len(mappings['items'])} addressable item(s), "
        f"{len(mappings['locations'])} addressable location(s)"
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
