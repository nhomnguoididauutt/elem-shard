import unittest
import tempfile
import json
import io
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch
import measure_android as meter
from measure_android import deltas, parse_pss, summary, timestamps


class PerformanceParsing(unittest.TestCase):
    def test_partial_report(self):
        def adb(cmd, **kwargs):
            answer = {"devices":"test123\tdevice", "pidof":"123",
                      "--list":"SurfaceView com.UnityTechnologies.URPBlank",
                      "meminfo":"TOTAL PSS: 56000", "--latency":"0 0 0"}
            return SimpleNamespace(stdout=next(value for key,value in answer.items() if key in cmd))

        with tempfile.TemporaryDirectory() as folder, patch.object(meter,"ROOT",Path(folder)), \
                patch("sys.argv",["measure_android","--seconds","1"]), \
                patch("sys.stdout",io.StringIO()), patch("subprocess.run",adb), \
                patch("time.monotonic",side_effect=[0,1,1]):
            with self.assertRaises(SystemExit) as error:
                meter.main()
            self.assertEqual(error.exception.code,2)
            report = json.loads(next(Path(folder).rglob("summary.json")).read_text())
            self.assertEqual(report["status"],"partial")
            self.assertIsNone(report["fps"])
            self.assertEqual(report["peak_pss_kib"],56000)
            self.assertTrue(next(Path(folder).rglob("samples.csv")).is_file())

    def test_memory(self):
        self.assertEqual(parse_pss(" TOTAL PSS: 12345 TOTAL RSS: 50000"), 12345)
        self.assertEqual(parse_pss("  TOTAL   9988   120"), 9988)
        self.assertIsNone(parse_pss("permission denied"))

    def test_actual_presentation(self):
        data = "16666667\n0 0 0\n1 9223372036854775807 2\n7 30 8\n1 20 8\n4 20 9"
        self.assertEqual(timestamps(data), [20,30])

    def test_no_double_count(self):
        self.assertEqual(deltas(20000000,[1,20000000,36000000]),(36000000,[16],0))
        self.assertEqual(deltas(36,[1,36]),(36,[],0))

    def test_gap(self):
        self.assertEqual(deltas(1,[10,20]),(20,[],1))
        self.assertEqual(deltas(1,[]),(None,[],1))

    def test_summary(self):
        report = summary([20,30,50],[100,220],0,.1,"sample")
        self.assertEqual((report["fps"],report["p95_ms"],report["peak_pss_kib"]),(30,50,220))
        self.assertIsNone(summary([],[],1,1,"partial")["fps"])


if __name__ == "__main__":
    unittest.main()
