from pathlib import Path
import unittest
import xml.etree.ElementTree as ET


ROOT = Path(__file__).resolve().parents[1]


class StaticRegressionTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.source = (ROOT / "AmongUsPet.cs").read_text(encoding="utf-8")
        cls.game = (ROOT / "PetGame.cs").read_text(encoding="utf-8")
        cls.all_source = cls.source + "\n" + cls.game
        cls.build = (ROOT / "build.ps1").read_text(encoding="utf-8")

    def test_old_scared_branch_is_removed(self):
        self.assertNotIn("wasScared", self.all_source)
        self.assertNotIn("else if (wasScared)", self.all_source)

    def test_cursor_is_converted_to_client_dips(self):
        self.assertNotIn("Cursor.Position", self.source)
        self.assertIn("ScreenToClient", self.source)
        self.assertIn("TransformToDevice", self.source)

    def test_native_window_long_signatures_are_explicit(self):
        self.assertIn('EntryPoint = "GetWindowLongPtrW"', self.source)
        self.assertIn('EntryPoint = "GetWindowLongW"', self.source)
        self.assertIn("unchecked((uint)GetWindowLong32", self.source)

    def test_effects_are_bounded_and_framerate_independent(self):
        self.assertIn("while (streaks.Count > 40)", self.game)
        self.assertIn("dt * 25", self.game)
        self.assertNotIn("dt * 60", self.all_source)
        self.assertIn("Math.Exp(-1.8 * dt)", self.game)

    def test_pause_and_single_instance_are_present(self):
        self.assertIn("volatile bool jumpRequested", self.source)
        self.assertIn("new Mutex(true", self.source)
        self.assertIn("void TogglePause()", self.source)

    def test_manifest_and_build_are_wired(self):
        manifest = ET.parse(ROOT / "app.manifest")
        text = (ROOT / "app.manifest").read_text(encoding="utf-8")
        self.assertIn("PerMonitorV2", text)
        self.assertIsNotNone(manifest.getroot())
        self.assertIn("/win32manifest", self.build)
        self.assertIn("@compilerArgs", self.build)
        self.assertNotIn("Start-Process -ArgumentList $argLine", self.build)

    def test_generated_binary_is_ignored(self):
        self.assertIn("bin/", (ROOT / ".gitignore").read_text(encoding="utf-8"))

    def test_game_has_thirty_actions(self):
        enum_body = self.game.split("public enum PetAction", 1)[1].split("{", 1)[1].split("}", 1)[0]
        names = [line.strip().rstrip(",") for line in enum_body.splitlines()
                 if line.strip() and not line.strip().startswith("//")]
        self.assertEqual(30, len(names))
        self.assertIn("KineticCharge", names)
        self.assertIn("ClimbDown", names)

    def test_real_windows_and_cursor_grab_are_wired(self):
        self.assertIn("EnumWindows", self.game)
        self.assertIn("GetWindowRect", self.game)
        self.assertIn("GetAsyncKeyState", self.game)
        self.assertIn("ThrowGamePet", self.game)
        self.assertIn("StealGameEnergy", self.game)
        self.assertIn("EjectGamePet", self.game)

    def test_build_compiles_all_csharp_files(self):
        self.assertIn("Get-ChildItem", self.build)
        self.assertIn("$sourceFiles", self.build)
        self.assertIn("PetGame.cs", (ROOT / "README.md").read_text(encoding="utf-8"))

    def test_runtime_error_handler_and_ground_platform_are_present(self):
        self.assertIn("void HandleRuntimeError(Exception ex)", self.game)
        self.assertIn("Rect floor = new Rect(workArea.Left, workArea.Bottom - 4", self.game)
        self.assertIn("gPlatformTimer = 1.0", self.game)


if __name__ == "__main__":
    unittest.main()
