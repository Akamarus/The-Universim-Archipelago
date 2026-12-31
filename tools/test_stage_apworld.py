import importlib.util
import pathlib
import tempfile
import unittest


SCRIPT_PATH = pathlib.Path(__file__).with_name("stage_apworld.py")


class StageApworldTests(unittest.TestCase):
    def test_replaces_stale_tree_and_verifies_identical_files(self) -> None:
        module = self._load_module()
        with tempfile.TemporaryDirectory() as temporary_directory:
            root = pathlib.Path(temporary_directory)
            repository = root / "repository"
            source = repository / "world" / "the_universim"
            source.mkdir(parents=True)
            (source / "__init__.py").write_text("game = 'The Universim'\n", encoding="utf-8")
            (source / "data").mkdir()
            (source / "data" / "catalog.json").write_text("{}\n", encoding="utf-8")

            checkout = root / "archipelago"
            target = checkout / "worlds" / "the_universim"
            target.mkdir(parents=True)
            (checkout / "Utils.py").write_text("", encoding="utf-8")
            (target / "stale.py").write_text("stale\n", encoding="utf-8")

            staged = module.stage_world(repository, checkout)

            self.assertEqual(target.resolve(), staged)
            self.assertFalse((target / "stale.py").exists())
            self.assertEqual(module.tree_hashes(source), module.tree_hashes(target))

    def test_rejects_a_directory_that_is_not_an_archipelago_checkout(self) -> None:
        module = self._load_module()
        with tempfile.TemporaryDirectory() as temporary_directory:
            root = pathlib.Path(temporary_directory)
            repository = root / "repository"
            (repository / "world" / "the_universim").mkdir(parents=True)
            invalid_checkout = root / "not-archipelago"
            (invalid_checkout / "worlds").mkdir(parents=True)

            with self.assertRaisesRegex(ValueError, "Archipelago checkout"):
                module.stage_world(repository, invalid_checkout)

    def _load_module(self):
        self.assertTrue(SCRIPT_PATH.exists(), f"Staging tool does not exist: {SCRIPT_PATH}")
        spec = importlib.util.spec_from_file_location("stage_apworld", SCRIPT_PATH)
        self.assertIsNotNone(spec)
        self.assertIsNotNone(spec.loader)
        module = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(module)
        return module


if __name__ == "__main__":
    unittest.main()
