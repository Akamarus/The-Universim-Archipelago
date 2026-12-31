from __future__ import annotations

import argparse
import hashlib
import os
import shutil
from pathlib import Path


WORLD_DIRECTORY = "the_universim"


def tree_hashes(root: Path) -> dict[str, str]:
    root = root.resolve()
    hashes: dict[str, str] = {}
    for path in sorted(root.rglob("*")):
        if not path.is_file() or "__pycache__" in path.parts or path.suffix == ".pyc":
            continue
        relative = path.relative_to(root).as_posix()
        hashes[relative] = hashlib.sha256(path.read_bytes()).hexdigest()
    return hashes


def stage_world(repository_root: Path, checkout: Path) -> Path:
    repository_root = repository_root.resolve()
    checkout = checkout.resolve()
    source = (repository_root / "world" / WORLD_DIRECTORY).resolve()
    worlds_directory = (checkout / "worlds").resolve()
    target = (worlds_directory / WORLD_DIRECTORY).resolve()

    if not source.is_dir():
        raise ValueError(f"World source directory does not exist: {source}")
    if not worlds_directory.is_dir() or not (checkout / "Utils.py").is_file():
        raise ValueError(f"Not an Archipelago checkout: {checkout}")
    if target.parent != worlds_directory or target.name != WORLD_DIRECTORY:
        raise ValueError(f"Unsafe staging target: {target}")
    if source == target or source in target.parents or target in source.parents:
        raise ValueError("World source and staging target must be separate trees")

    if target.exists():
        shutil.rmtree(target)
    shutil.copytree(
        source,
        target,
        ignore=shutil.ignore_patterns("__pycache__", "*.pyc"),
    )

    source_hashes = tree_hashes(source)
    target_hashes = tree_hashes(target)
    if source_hashes != target_hashes:
        raise RuntimeError("Staged world does not match the repository source")
    return target


def main() -> int:
    parser = argparse.ArgumentParser(
        description="Stage The Universim world into an explicit Archipelago source checkout."
    )
    parser.add_argument(
        "--checkout",
        type=Path,
        help="Path to an Archipelago source checkout. Defaults to ARCHIPELAGO_SOURCE_DIR.",
    )
    arguments = parser.parse_args()

    checkout = arguments.checkout
    if checkout is None:
        configured = os.environ.get("ARCHIPELAGO_SOURCE_DIR")
        if not configured:
            parser.error("provide --checkout or set ARCHIPELAGO_SOURCE_DIR")
        checkout = Path(configured)

    repository_root = Path(__file__).resolve().parents[1]
    target = stage_world(repository_root, checkout)
    print(f"Staged and verified {len(tree_hashes(target))} files at {target}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
