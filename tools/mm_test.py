"""Maker's Mark adapter for the shared RimWorldDevTests launcher: every command passes through with this mod's config.

  python tools/mm_test.py status
  python tools/mm_test.py run makersmark-specialties --seed 1
  python tools/mm_test.py close-session

The harness lives in the Templates checkout. Set RIMWORLD_DEV_TESTS_ROOT (the harness folder) or TEMPLATES_ROOT if it is
not at E:/Coding/Templates. An absolute default, so a git worktree of this repo finds it too.
"""
from pathlib import Path
import os
import runpy
import sys

ROOT = Path(__file__).resolve().parents[1]
TEMPLATES = Path(os.environ.get("TEMPLATES_ROOT", "E:/Coding/Templates"))
HARNESS = Path(os.environ.get("RIMWORLD_DEV_TESTS_ROOT", str(TEMPLATES / "tools" / "rimworld-dev-tests")))
LAUNCHER = HARNESS / "rimtest.py"
CONFIG = ROOT / "DevTests" / "devtests.json"

if not LAUNCHER.is_file():
    sys.exit(f"shared harness not found: {LAUNCHER}; set RIMWORLD_DEV_TESTS_ROOT to its checkout")
sys.argv = [str(LAUNCHER), "--config", str(CONFIG)] + sys.argv[1:]
runpy.run_path(str(LAUNCHER), run_name="__main__")
