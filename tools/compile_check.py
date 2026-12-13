"""Compile Slagwake's C# against the installed Unity editor's DLLs, without opening Unity.

Catches compile errors when the editor can't run (no license, CI without Unity).
It does not replace Unity's own compile: Unity is still the source of truth.

    python tools/compile_check.py            # Runtime + Editor-free tests
    python tools/compile_check.py --tests    # also build and run the EditMode logic tests

Needs: the Unity editor version from ProjectSettings/ProjectVersion.txt (or UNITY_EDITOR_DATA set
to its Editor/Data folder). Tests use the .NET SDK inside the Unity editor and need NuGet access the first time.
"""
import glob
import os
import re
import shutil
import subprocess
import sys
import tarfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CACHE = os.path.join(ROOT, "Temp", "compile_check")  # Temp/ is gitignored


def editor_data():
    if os.environ.get("UNITY_EDITOR_DATA"):
        return os.environ["UNITY_EDITOR_DATA"]
    ver_file = os.path.join(ROOT, "ProjectSettings", "ProjectVersion.txt")
    ver = re.search(r"m_EditorVersion: (\S+)", open(ver_file).read()).group(1)
    return rf"C:\Program Files\Unity\Hub\Editor\{ver}\Editor\Data"


DATA = editor_data()
DOTNET = os.path.join(DATA, "DotNetSdk", "dotnet.exe")
CSC = glob.glob(os.path.join(DATA, "DotNetSdk", "sdk", "*", "Roslyn", "bincore", "csc.dll"))[0]
NETSTD = os.path.join(DATA, "NetStandard", "ref", "2.1.0", "netstandard.dll")
ENGINE = sorted(glob.glob(os.path.join(DATA, "Managed", "UnityEngine", "UnityEngine.*Module.dll"))) + [
    os.path.join(DATA, "Managed", "UnityEngine", "Unity.Scripting.dll")]
DEFINES = ["UNITY_6000_0_OR_NEWER", "UNITY_2023_1_OR_NEWER", "UNITY_2022_3_OR_NEWER", "UNITY_2021_3_OR_NEWER",
           "UNITY_2020_1_OR_NEWER", "UNITY_2019_4_OR_NEWER", "UNITY_STANDALONE_WIN", "UNITY_STANDALONE",
           "ENABLE_INPUT_SYSTEM", "UNITY_INPUT_SYSTEM_ENABLE_PHYSICS", "UNITY_64", "NET_STANDARD_2_1", "NET_STANDARD"]


def csc(out, sources, refs, extra=()):
    rsp = out + ".rsp"
    with open(rsp, "w", encoding="utf-8") as f:
        f.write("\n".join([
            "-target:library", "-nostdlib+", "-noconfig", "-unsafe+", "-nowarn:1701,1702,0436,0618,0649,1591",
            "-langversion:9.0", "-deterministic", "-nologo", "-preferreduilang:en", f"-out:\"{out}\"",
            f"-define:{';'.join(DEFINES)}", *extra,
            *[f"-r:\"{r}\"" for r in [NETSTD, *ENGINE, *refs]],
            *[f"\"{s}\"" for s in sources],
        ]))
    r = subprocess.run([DOTNET, CSC, f"@{rsp}"], capture_output=True, text=True)
    errors = [l for l in r.stdout.splitlines() if ": error " in l]
    return r.returncode, errors


def package_dll(name, folder, asm):
    """Build a Unity package from the tarball the editor ships, once."""
    out = os.path.join(CACHE, asm + ".dll")
    if os.path.exists(out):
        return out
    tgz = glob.glob(os.path.join(DATA, "Resources", "PackageManager", "Editor", name + "-*.tgz"))[0]
    dst = os.path.join(CACHE, name)
    shutil.rmtree(dst, ignore_errors=True)
    with tarfile.open(tgz) as t:
        t.extractall(dst, filter="data")
    src = [p for p in glob.glob(os.path.join(dst, "package", folder, "**", "*.cs"), recursive=True)
           if "InputForUI" not in p]  # Editor/ files belong to this asmdef too, guarded by UNITY_EDITOR
    code, errors = csc(out, src, [])
    if code:
        sys.exit(f"fail: could not build {name}\n" + "\n".join(errors[:20]))
    return out


def check_unity_object_files():
    """Unity finds a MonoBehaviour/ScriptableObject's script by file name: class Foo must live in Foo.cs."""
    bad = []
    for path in glob.glob(os.path.join(ROOT, "Assets", "_Slagwake", "Scripts", "**", "*.cs"), recursive=True):
        src = open(path, encoding="utf-8").read()
        for m in re.finditer(r"class\s+(\w+)\s*:\s*(MonoBehaviour|ScriptableObject|EnemyData|PooledFx)\b", src):
            if m.group(1) != os.path.splitext(os.path.basename(path))[0]:
                bad.append(f"{os.path.relpath(path, ROOT)}: class {m.group(1)} must be in {m.group(1)}.cs")
    if bad:
        print("fail: Unity object class/file names\n" + "\n".join(bad))
        sys.exit(1)


def main():
    os.makedirs(CACHE, exist_ok=True)
    check_unity_object_files()
    input_dll = package_dll("com.unity.inputsystem", "InputSystem", "Unity.InputSystem")

    scripts = os.path.join(ROOT, "Assets", "_Slagwake", "Scripts")
    runtime = glob.glob(os.path.join(scripts, "Runtime", "**", "*.cs"), recursive=True)
    out = os.path.join(CACHE, "Slagwake.Runtime.dll")
    code, errors = csc(out, runtime, [input_dll])
    if code:
        print("fail: Slagwake.Runtime")
        print("\n".join(e.replace(ROOT + os.sep, "") for e in errors))
        sys.exit(1)
    print(f"ok: Slagwake.Runtime ({len(runtime)} files)")

    editor = glob.glob(os.path.join(scripts, "Editor", "**", "*.cs"), recursive=True)
    if editor:
        # Package assemblies (URP, AI Navigation...) exist once Unity has compiled the project; reuse them.
        packages = [d for d in glob.glob(os.path.join(ROOT, "Library", "ScriptAssemblies", "*.dll"))
                    if not os.path.basename(d).startswith(("Slagwake", "Unity.InputSystem"))]
        if not packages:
            print("skip: Slagwake.Editor needs Unity to have compiled the packages once (Library/ScriptAssemblies)")
            return run_tests(out, input_dll) if "--tests" in sys.argv else None
        editor_refs = [*glob.glob(os.path.join(DATA, "Managed", "UnityEngine", "UnityEditor.*Module.dll")),
                       out, input_dll, *packages]
        global DEFINES
        DEFINES = DEFINES + ["UNITY_EDITOR", "UNITY_EDITOR_WIN"]
        code, errors = csc(os.path.join(CACHE, "Slagwake.Editor.dll"), editor, editor_refs)
        if code:
            print("fail: Slagwake.Editor")
            print("\n".join(e.replace(ROOT + os.sep, "") for e in errors))
            sys.exit(1)
        print(f"ok: Slagwake.Editor ({len(editor)} files)")

    if "--tests" in sys.argv:
        run_tests(out, input_dll)


def run_tests(runtime_dll, input_dll):
    """Run the EditMode logic tests outside Unity through a throwaway NUnitLite console project.

    shortcut: only tests that avoid Unity's native engine calls can pass here (pure logic, Vector3 math).
    Tests touching GameObjects run in Unity once the editor is licensed.
    """
    proj = os.path.join(CACHE, "testhost")
    os.makedirs(proj, exist_ok=True)
    tests = glob.glob(os.path.join(ROOT, "Assets", "_Slagwake", "Scripts", "Tests", "EditMode", "**", "*.cs"),
                      recursive=True)
    refs = "\n".join(f'<Reference Include="{os.path.splitext(os.path.basename(r))[0]}"><HintPath>{r}</HintPath></Reference>'
                     for r in [runtime_dll, input_dll, *ENGINE])
    comp = "\n".join(f'<Compile Include="{t}" />' for t in tests)
    with open(os.path.join(proj, "testhost.csproj"), "w", encoding="utf-8") as f:
        f.write(f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework>
  <EnableDefaultCompileItems>false</EnableDefaultCompileItems><Nullable>disable</Nullable>
  <NoWarn>CS0436;CS1701;CS1702</NoWarn></PropertyGroup>
  <ItemGroup><PackageReference Include="NUnit" Version="3.14.0" /><PackageReference Include="NUnitLite" Version="3.14.0" /></ItemGroup>
  <ItemGroup>{refs}</ItemGroup>
  <ItemGroup><Compile Include="Program.cs" />{comp}</ItemGroup>
</Project>""")
    with open(os.path.join(proj, "Program.cs"), "w", encoding="utf-8") as f:
        f.write("public static class P { public static int Main(string[] a) => "
                "new NUnitLite.AutoRun(typeof(Slagwake.Tests.Marker).Assembly).Execute(a); }\n")
    env = dict(os.environ, DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1")
    r = subprocess.run([DOTNET, "run", "--project", proj, "--", "--noresult", "--noheader"], env=env,
                       capture_output=True, text=True)
    lines = r.stdout.splitlines()
    summary = [l for l in lines if "Test Count" in l or "Failed :" in l or ") " in l[:6]]
    print("\n".join(summary[-40:]) or r.stdout[-3000:] + r.stderr[-2000:])
    if r.returncode:
        print("fail: tests")
        sys.exit(1)
    print("ok: tests")


if __name__ == "__main__":
    main()
