"""Algorithm fixtures only. These fabricated wall times are never benchmark evidence."""
import csv
import hashlib
import importlib.util
import json
from pathlib import Path
import tempfile
import unittest


TOOL = Path(__file__).resolve().parents[1] / "tools/art_v114/compare_dice_frames.py"
spec = importlib.util.spec_from_file_location("v114_frame_comparison", TOOL)
frames = importlib.util.module_from_spec(spec)
spec.loader.exec_module(frames)


class DiceFrameComparisonTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.directory = Path(temporary.name)

    def sample(self, name, mode="off", *, shader="body", lower="1.900000", upper="2.900000", **fields):
        folder = self.directory / name
        folder.mkdir()
        settings = {
            "off": (1, 1, False, "None", False),
            "msaa4": (4, 4, False, "None", False),
            "smaa": (1, 1, True, "SubpixelMorphologicalAntiAliasing", True),
        }
        msaa, world, post, antialiasing, output = settings[mode]
        image = b"synthetic fingerprint fixture"
        (folder / "world.png").write_bytes(image)
        info = {
            "unity": "6000.6.7f1", "os": "Windows", "cpu": "cpu", "gpu": "gpu", "api": "D3D11",
            "width": 1920, "height": 1080, "canvasScale": 1., "cameraSize": 6.75, "quality": "PC",
            "qualityLevel": 0, "warmup": 120, "frames": 360, "scenario": "MaximumPool", "clock": "Wall",
            "rawFile": "frames.csv", "cpuSamples": 0, "gpuSamples": 0, "shader": shader, "aaMode": mode,
            "msaa": msaa, "worldSamples": world, "cameraPost": post, "cameraAA": antialiasing, "smaaOutput": output,
            "uiSamples": 4, "toneNeutral": True, "cameraAllowMSAA": True, "pipelineGuid": "pipeline",
            "rendererGuid": "renderer", "cameraPath": "Main", "cameraPose": "test pose", "uiCameraPath": "UIDice",
            "cameraAAQuality": "High", "dieShaderSha256": "a" * 64, "config": "p1.1.4", "source": name,
            "runtimeMvid": "fixture-runtime", "worldPngSha256": hashlib.sha256(image).hexdigest(),
            "wallMedianMs": float(lower), "wallP95Ms": float(upper),
        }
        for camera, samples in (("world",world),("ui",4)):
            info[camera + "Attachment"] = camera + " color"
            for phase in ("Opaque", "Transparent"):
                info[camera + phase] = dict(colorName=camera+" color", format="R8G8B8A8_UNorm",
                                            resourceIndex=17, width=1920, height=1080, nativeSamples=samples, colorSamples=samples)
                info[camera + phase]["pass"] = "Draw" + phase + "Objects"
        info.update(fields)
        path = folder / "sample.json"
        path.write_text(json.dumps(info), encoding="utf8")
        with (folder / "frames.csv").open("w", newline="") as stream:
            writer = csv.writer(stream)
            writer.writerow(["frame", "focused", "wall_ms"])
            for index in range(360):
                writer.writerow([index, 1, lower if index % 2 == 0 else upper])
        return path

    @staticmethod
    def erase(path, *fields):
        data = json.loads(path.read_text(encoding="utf8"))
        for key in fields:
            del data[key]
        path.write_text(json.dumps(data), encoding="utf8")

    def test_off_to_4x_exact_threshold_and_nearest_rank_quantile(self):
        off = self.sample("base")
        four = self.sample("four", "msaa4", lower="2.400000", upper="10.000000")
        report = frames.compare(off, four, "aa")
        self.assertIs(report["isolatedAA"], True)
        self.assertIs(report["passed"], True)
        self.assertEqual((report["baselineMedianMs"], report["baselineP95Ms"], report["sampleP95Ms"],
                          report["medianDeltaMs"]), (1.9, 2.9, 10., .5))
        self.assertEqual(report["gpuSamples"], [0, 0])

    def test_off_to_smaa_same_asset_samples_uses_raw_over_limit(self):
        off = self.sample("base")
        smaa = self.sample("smaa", "smaa", lower="2.400001")
        result = frames.compare(off, smaa, "aa")
        self.assertEqual(result["aaMode"], ["off", "smaa"])
        self.assertEqual(result["medianDeltaMs"], .500001)
        self.assertIs(result["passed"], False)
        with self.assertRaisesRegex(ValueError, "off ->"):
            frames.compare(smaa, off, "aa")

    def test_incomplete_or_inconsistent_rendergraph_never_proves_aa(self):
        off = self.sample("base")
        failures = ({"uiSamples": 1}, {"cameraPost": False}, {"smaaOutput": False}, {"toneNeutral": False},
                    {"worldSamples": 4}, {"cameraAllowMSAA": False}, {"cameraAA": "None"},
                    {"cameraPost": 1}, {"cameraAAQuality": ""}, {"uiCameraPath": "Main"})
        for index, changes in enumerate(failures):
            with self.subTest(changes=changes):
                sample = self.sample(str(index), "smaa", **changes)
                with self.assertRaises(ValueError):
                    frames.compare(off, sample, "aa")
        missing = self.sample("missing", "smaa")
        self.erase(missing, "pipelineGuid")
        with self.assertRaisesRegex(ValueError, "pipelineGuid"):
            frames.compare(off, missing, "aa")

    def test_each_transparent_pass_must_use_the_same_measured_color_resource(self):
        off = self.sample("off")
        for index, (camera, change) in enumerate((("world", {"resourceIndex": 7}), ("world", {"nativeSamples": 1}),
                ("world", {"colorSamples": 1}), ("world", {"pass": "DrawOpaqueObjects"}),
                ("ui", {"format": "None"}), ("ui", {"width": 17}), ("ui", {"colorName": "unused"}))):
            with self.subTest(camera=camera, change=change):
                sample = self.sample("trans"+str(index), "msaa4")
                r = json.loads(sample.read_text("utf8"))
                r[camera+"Transparent"].update(change)
                sample.write_text(json.dumps(r), "utf8")
                with self.assertRaises(ValueError):
                    frames.compare(off, sample, "aa")
        missing = self.sample("old-schema", "msaa4")
        self.erase(missing,"worldTransparent")
        with self.assertRaisesRegex(ValueError, "world Transparent"):
            frames.compare(off, missing, "aa")

    def test_camera_asset_runtime_and_shader_identity(self):
        off = self.sample("base")
        for index, field in enumerate(("cameraPose", "cameraPath", "rendererGuid", "pipelineGuid", "uiCameraPath",
                                       "cameraAAQuality", "runtimeMvid", "config", "width")):
            with self.subTest(field=field):
                changed = self.sample(str(index), "msaa4", **{field: "other"})
                with self.assertRaisesRegex(ValueError, field):
                    frames.compare(off, changed, "aa")
        same_name = self.sample("newShaderBits", "msaa4", dieShaderSha256="b"*64)
        self.assertEqual(frames.compare(off, same_name)["comparison"], "combined")
        with self.assertRaisesRegex(ValueError, "combined"):
            frames.compare(off, same_name, "aa")
        for index, digest in enumerate(("bogus", "A"*64)):
            baseline = self.sample("badbase"+str(index), dieShaderSha256=digest)
            changed = self.sample("badcandidate"+str(index), "msaa4", dieShaderSha256=digest)
            with self.assertRaisesRegex(ValueError, "dieShaderSha256"):
                frames.compare(baseline, changed, "aa")

    def test_legacy_shader_update_and_combined_explicitly_have_no_aa_conclusion(self):
        off = self.sample("base")
        self.erase(off, "aaMode", "dieShaderSha256", "worldSamples")
        changed = self.sample("shader", shader="new")
        self.erase(changed, "aaMode", "dieShaderSha256", "worldSamples")
        self.assertEqual(frames.compare(off, changed, "shader")["comparison"], "shader")
        self.assertIs(frames.compare(off, changed)["isolatedAA"], False)
        for mode in ("msaa4", "smaa"):
            pair = self.sample(mode, mode, shader="new")
            result = frames.compare(off, pair)
            self.assertEqual(result["comparison"], "combined")
            self.assertIs(result["isolatedAA"], False)
            with self.assertRaisesRegex(ValueError, "combined"):
                frames.compare(off, pair, "aa")
        four = self.sample("new", "msaa4")
        with self.assertRaises(ValueError):
            frames.compare(off, four, "aa")

    def test_raw_quantile_and_graph_image_must_match(self):
        off = self.sample("base")
        tampered = self.sample("wrong", "msaa4", wallMedianMs=3)
        with self.assertRaisesRegex(ValueError, "wallMedianMs"):
            frames.compare(off, tampered)
        altered = self.sample("altered", "smaa")
        (altered.parent / "world.png").write_bytes(b"changed")
        with self.assertRaisesRegex(ValueError, "world.png"):
            frames.compare(off, altered)
        p95 = self.sample("p95", "smaa", wallP95Ms=2)
        with self.assertRaisesRegex(ValueError, "wallP95Ms"):
            frames.compare(off, p95)

    def test_nonfinite_unfocused_missing_and_out_of_order_raw(self):
        off = self.sample("base")
        for i, change in enumerate(("0,1,NaN", "0,1,Infinity", "0,1,0", "0,0,1.900000", "1,1,1.900000", "")):
            with self.subTest(row=change):
                altered = self.sample("raw"+str(i), "msaa4")
                raw = altered.parent/"frames.csv"
                lines = raw.read_text().splitlines()
                raw.write_text("\n".join(lines[:1]+([change] if change else [])+lines[2:])+"\n")
                with self.assertRaises(ValueError):
                    frames.compare(off, altered, "aa")


if __name__ == "__main__":
    unittest.main()
