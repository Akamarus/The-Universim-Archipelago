import copy
import importlib.util
import pathlib
import unittest


VALIDATOR_PATH = pathlib.Path(__file__).resolve().parents[1] / "catalog_validation.py"


class CatalogValidationTests(unittest.TestCase):
    def setUp(self) -> None:
        self.catalog = {
            "catalog_version": 1,
            "game": "The Universim",
            "id_status": "provisional",
            "capabilities": ["research.recreation"],
            "items": [
                {
                    "kind": "addressable",
                    "id": 35_272_001,
                    "ap_name": "Recreation Knowledge",
                    "classification": "progression",
                    "capability": "research.recreation",
                    "progressive_level": 1,
                    "pool_count": 1,
                    "duplicate_behavior": "no_effect",
                    "release_tier": "prototype",
                },
                {
                    "kind": "event",
                    "id": None,
                    "ap_name": "Victory",
                    "classification": "progression",
                    "release_tier": "prototype",
                },
            ],
            "locations": [
                {
                    "kind": "addressable",
                    "id": 35_273_001,
                    "ap_name": "Primitive Tools",
                    "category": "research",
                    "era": "stone",
                    "game_id": "Primitive Tools",
                    "detector": "research_completed",
                    "requires": [],
                    "release_tier": "prototype",
                },
                {
                    "kind": "event",
                    "id": None,
                    "ap_name": "Prototype Complete",
                    "category": "event",
                    "era": "stone",
                    "detector": "generation_event",
                    "requires": ["research.recreation"],
                    "release_tier": "prototype",
                },
            ],
        }

    def test_accepts_the_prototype_catalog(self) -> None:
        self.assertEqual([], self._errors(self.catalog))

    def test_rejects_duplicate_names(self) -> None:
        duplicate = copy.deepcopy(self.catalog["items"][0])
        duplicate["id"] = 35_272_002
        self.catalog["items"].append(duplicate)

        self.assert_error_contains(self.catalog, "duplicate item name")

    def test_rejects_duplicate_numeric_ids_across_items_and_locations(self) -> None:
        self.catalog["locations"][0]["id"] = 35_272_001

        self.assert_error_contains(self.catalog, "duplicate numeric id")

    def test_rejects_missing_stable_game_id_on_addressable_location(self) -> None:
        del self.catalog["locations"][0]["game_id"]

        self.assert_error_contains(self.catalog, "game_id")

    def test_rejects_unknown_item_capability(self) -> None:
        self.catalog["items"][0]["capability"] = "research.unknown"

        self.assert_error_contains(self.catalog, "undefined capability")

    def test_rejects_invalid_release_tier(self) -> None:
        self.catalog["items"][0]["release_tier"] = "someday"

        self.assert_error_contains(self.catalog, "release_tier")

    def test_rejects_location_requirement_for_undefined_capability(self) -> None:
        self.catalog["locations"][1]["requires"] = ["research.unknown"]

        self.assert_error_contains(self.catalog, "undefined capability")

    def test_generation_events_require_null_ids_and_are_not_addressable(self) -> None:
        self.assertEqual([], self._errors(self.catalog))
        validator = self._load_validator()

        self.assertEqual(
            {
                "items": {"Recreation Knowledge": 35_272_001},
                "locations": {"Primitive Tools": 35_273_001},
            },
            validator.addressable_mappings(self.catalog),
        )

        self.catalog["items"][1]["id"] = 35_272_999
        self.assert_error_contains(self.catalog, "event id")

    def assert_error_contains(self, document: dict, expected: str) -> None:
        errors = self._errors(document)
        self.assertTrue(
            any(expected.casefold() in error.casefold() for error in errors),
            f"Expected an error containing {expected!r}; got {errors!r}",
        )

    def _errors(self, document: dict) -> list[str]:
        validator = self._load_validator()
        return validator.validate_catalog_document(document)

    def _load_validator(self):
        self.assertTrue(
            VALIDATOR_PATH.exists(),
            f"Catalog validator does not exist: {VALIDATOR_PATH}",
        )
        spec = importlib.util.spec_from_file_location("validate_catalog", VALIDATOR_PATH)
        self.assertIsNotNone(spec)
        self.assertIsNotNone(spec.loader)
        module = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(module)
        self.assertTrue(hasattr(module, "validate_catalog_document"))
        self.assertTrue(hasattr(module, "addressable_mappings"))
        return module


if __name__ == "__main__":
    unittest.main()
