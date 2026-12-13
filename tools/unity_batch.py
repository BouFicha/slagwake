"""Run a Slagwake.Editor.Batch method in Unity batch mode and print its report.

    python tools/unity_batch.py Probe -sw-probe "Assets/a.glb;Assets/b.fbx"
    python tools/unity_batch.py BuildContent
    python tools/unity_batch.py --tests EditMode      # Unity's own test run

The full editor log goes to FetchCache/unity_<method>.log. Exit code is Unity's.
"""
import os
import re
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def unity_exe():
    ver = re.search(r"m_EditorVersion: (\S+)", open(os.path.join(ROOT, "ProjectSettings", "ProjectVersion.txt")).read()).group(1)
    return rf"C:\Program Files\Unity\Hub\Editor\{ver}\Editor\Unity.exe"


def main():
    args = sys.argv[1:]
    if not args:
        sys.exit(__doc__)
    os.makedirs(os.path.join(ROOT, "FetchCache"), exist_ok=True)
    if args[0] == "--tests":
        platform = args[1] if len(args) > 1 else "EditMode"
        log = os.path.join(ROOT, "FetchCache", f"unity_tests_{platform}.log")
        results = os.path.join(ROOT, "FetchCache", f"tests_{platform}.xml")
        cmd = [unity_exe(), "-batchmode", "-projectPath", ROOT, "-runTests", "-testPlatform", platform,
               "-testResults", results, "-logFile", log]
    else:
        method = args[0]
        log = os.path.join(ROOT, "FetchCache", f"unity_{method}.log")
        report = os.path.join(ROOT, "FetchCache", f"batch_{method.lower()}.txt")
        if os.path.exists(report):
            os.remove(report)
        cmd = [unity_exe(), "-batchmode", "-quit", "-projectPath", ROOT, "-executeMethod", f"Slagwake.Editor.Batch.{method}",
               "-logFile", log, *args[1:]]
    code = subprocess.call(cmd)
    text = open(log, encoding="utf-8", errors="replace").read() if os.path.exists(log) else ""
    for line in text.splitlines():
        if re.search(r"error CS\d+|Exception:|Scripts have compiler errors|Assertion failed", line):
            print("log:", line.strip())
    if args[0] == "--tests":
        m = re.search(r'<test-run[^>]*total="(\d+)"[^>]*passed="(\d+)"[^>]*failed="(\d+)"', open(results).read()) if os.path.exists(results) else None
        print(f"tests: total {m.group(1)} passed {m.group(2)} failed {m.group(3)}" if m else "tests: no results")
    elif os.path.exists(report):
        print(open(report, encoding="utf-8").read().rstrip())
    else:
        print("no report (method did not run: see the log)")
    print("exit", code)
    sys.exit(code)


if __name__ == "__main__":
    main()
