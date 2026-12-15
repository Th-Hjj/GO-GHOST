"""Build in a fresh directory. The authoring checkout, old packages and live site remain untouched."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import plistlib
import re
import shutil
import struct
import subprocess
import zipfile

from package_player import package_player

ROOT = Path(__file__).resolve().parents[1]
TARGETS = {"Windows": "StandaloneWindows64", "macOS": "StandaloneOSX", "Web": "WebGL"}
CHUNK = 15_000_000
LIMIT = 25 * 1024 * 1024
VERSION = re.search(r"^  bundleVersion: (.+)$", (ROOT / "ProjectSettings/ProjectSettings.asset").read_text(), re.M)[1].strip()
# 2D Animation creates a global GPU skinning buffer even with no SpriteSkin in the game.
OMIT = {"com.unity.ai.inference", "com.unity.ai.assistant", "com.unity.visualscripting", "com.unity.2d.animation"}


def require(ok, message):
    if not ok:
        raise RuntimeError(message)


def sha(data):
    return hashlib.sha256(data).hexdigest()


def snapshot(out):
    project = out / "Project"
    project.mkdir(parents=True, exist_ok=False)
    names = subprocess.check_output(
        ["git", "ls-files", "-z", "--cached", "--others", "--exclude-standard", "--", "Assets", "Packages", "ProjectSettings"],
        cwd=ROOT).decode().strip("\0").split("\0")
    sources = {}
    for name in sorted(set(names)):
        path = ROOT / name
        target = project / name
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(path, target)
        data = target.read_bytes()
        require(not data.startswith(b"version https://git-lfs.github.com/spec/"), "Missing LFS data: " + name)
        sources[name] = sha(data)
    manifest = project / "Packages/manifest.json"
    packages = json.loads(manifest.read_text())
    deps = packages["dependencies"]
    lock = json.loads((project / "Packages/packages-lock.json").read_text())["dependencies"]
    # The runtime save parser must survive removal of the authoring packages.
    deps["com.unity.nuget.newtonsoft-json"] = lock["com.unity.nuget.newtonsoft-json"]["version"]
    for name in OMIT:
        deps.pop(name, None)
    manifest.write_text(json.dumps(packages, indent=2) + "\n")
    for name in ("README.md", "Tools/web_player.html", "Tools/release_players.py", "Tools/package_player.py"):
        target = out / "Packaging" / name
        target.parent.mkdir(exist_ok=True, parents=True)
        shutil.copyfile(ROOT / name, target)
        sources[name] = sha(target.read_bytes())
    meta = {"version": VERSION, "base": subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip(),
            "source": sources, "releaseDependencies": deps}
    (out / "inputs.json").write_text(json.dumps(meta, indent=2, sort_keys=True))
    return project


def notices(project, stage):
    root = project / "Assets"
    game = root / "_Game"
    output = stage / "Licenses"
    for name, folder in [("Music", game / "Levels/L01_Duel/Audio/Music/Licenses"), ("SoundEffects", game / "Shared/Audio/Licenses")]:
        (output / name).mkdir(parents=True)
        for path in folder.iterdir():
            if path.suffix in {".txt", ".json"}:
                shutil.copyfile(path, output / name / path.name)
    fonts = output / "Fonts"
    fonts.mkdir()
    for name, src in [("BarlowCondensed", "BarlowCondensed/OFL.txt"), ("IBM-Plex", "IBMPlex/license.txt"),
                      ("JetBrainsMono", "JetBrainsMono/OFL.txt")]:
        shutil.copyfile(game / "Shared/Fonts" / src, fonts / (name + "-OFL.txt"))
    shutil.copyfile(root / "TextMesh Pro/Fonts/LiberationSans - OFL.txt", fonts / "LiberationSans-OFL.txt")


def check_arm64(data):
    if data.startswith(b"\xca\xfe\xba\xbe"):
        return any(struct.unpack_from(">I", data, 8 + 20*i)[0] == 0x100000c
                   for i in range(struct.unpack_from(">I", data, 4)[0]))
    return data[:8] == bytes.fromhex("cffaedfe0c000001")


def check_runtime(managed):
    dll = (managed / "Assembly-CSharp.dll").read_bytes()
    for symbol in (b"PlayMetrics", b"ConfigurePlaytestWave", b"DefeatCurrentBoss", b"get_f8Key", b"get_f9Key"):
        require(symbol not in dll, "Development code in player: " + str(symbol))
    require(b"GameSave" in dll and (managed / "Newtonsoft.Json.dll").is_file(), "Missing save runtime")
    require(not (managed / "Unity.InferenceEngine.dll").exists(), "Inference returned to release")
    require(not (managed / "Unity.2D.Animation.Runtime.dll").exists(), "GPU skinning returned to release")


def desktop(project, stage, target, packages):
    windows = target == "Windows"
    app = stage / "GO GHOST.app/Contents"
    data = stage / "GO GHOST_Data" if windows else app / "Resources/Data"
    check_runtime(data / "Managed")
    if windows:
        require((data / "app.info").read_text().splitlines() == ["Th Hong", "GO GHOST"], "Unexpected Windows identity")
        exe = (stage / "GO GHOST.exe").read_bytes()
        offset = struct.unpack_from("<I", exe, 60)[0]
        require(exe[offset:offset+6] == b"PE\0\0\x64\x86", "Not Windows x64")
    else:
        info = plistlib.loads((app / "Info.plist").read_bytes())
        require(info["CFBundleIdentifier"] == "com.thhong.goghost" and info["CFBundleShortVersionString"] == VERSION,
                "Unexpected macOS identity")
        require((app / "Resources" / info["CFBundleIconFile"]).is_file(), "Missing Mac icon")
        main = (app / "MacOS" / info["CFBundleExecutable"]).read_bytes()
        require(main[:4] == bytes.fromhex("cffaedfe") and check_arm64(main), "Expected arm64-only main executable")
        for entry in [*app.rglob("*.dylib"), *app.rglob("*.bundle")]:
            if entry.is_file():
                require(check_arm64(entry.read_bytes()), str(entry) + " lacks arm64")
    notices(project, stage)
    launch = "GO GHOST.exe" if windows else "GO GHOST.app on an Apple Silicon Mac"
    text = f"GO GHOST {VERSION}\nThomas Hong and Walker Grupp | Music by Efe Inan\n\nExtract the full ZIP, then open {launch}.\n\n"
    controls = (project.parent / "Packaging/README.md").read_text(encoding="utf-8").split("## Controls", 1)[1].strip()
    text += "Default controls\n"
    for row in controls.splitlines()[2:]:
        if not row.startswith("|"):
            break
        key, action = row.strip("|").split("|")
        text += f"{key.strip():<14}{action.strip()}\n"
    text += "\nUse Key Bindings in the menu to change controls. Continue resumes your saved mission.\n"
    (stage / "README.txt").write_text(text, encoding="utf-8")
    name = "Windows x64" if windows else "macOS Apple Silicon"
    archive = packages / f"GO GHOST {VERSION} - {name}.zip"
    package_player(stage, archive)
    return archive


def web(project, source, packages):
    check_runtime(project / "Library/Bee/artifacts/WebGL/ManagedStripped")
    stage = source.parent / "Site/go-ghost"
    build = stage / "Build"
    build.mkdir(parents=True)
    notices(project, stage)
    raw = source / "Build"
    files = {}
    def emit(name, blob):
        require(0 < len(blob) < LIMIT, f"{name} is empty or exceeds the per-file limit")
        (build / name).write_bytes(blob)
        files[name] = {"size": len(blob), "sha256": sha(blob)}
    for suffix in ("loader.js", "framework.js.unityweb", "wasm.unityweb"):
        name = "go-ghost." + suffix
        emit(name, (raw / name).read_bytes())
    data = (raw / "go-ghost.data.unityweb").read_bytes()
    parts = []
    for i in range(0, len(data), CHUNK):
        name = "go-ghost.data.unityweb.part" + str(len(parts))
        parts.append(name)
        emit(name, data[i:i+CHUNK])
    require(b"".join((build / n).read_bytes() for n in parts) == data, "Split payload mismatch")
    template = (project.parent / "Packaging/Tools/web_player.html").read_text(encoding="utf-8")
    html = template.replace("__VERSION__", VERSION).replace("__FILES__", json.dumps(files)).replace("__PARTS__", json.dumps(parts))
    (stage / "index.html").write_text(html, encoding="utf-8")
    archive = packages / f"GO GHOST {VERSION} - Web.zip"
    with zipfile.ZipFile(archive, "x", compression=zipfile.ZIP_DEFLATED, compresslevel=1) as z:
        for f in sorted(stage.rglob("*")):
            if f.is_file():
                z.write(f, f.relative_to(stage).as_posix())
    with zipfile.ZipFile(archive) as z:
        require(z.testzip() is None and "index.html" in z.namelist(), "Invalid Web package")
    return archive


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--editor", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--targets", choices=TARGETS, nargs="+", default=list(TARGETS))
    args = parser.parse_args()
    out, editor = args.output.resolve(), args.editor.resolve()
    require(not out.exists(), "Choose a new output directory. Previous releases are never replaced.")
    require(editor.is_file(), "Missing Unity binary")
    project = snapshot(out)
    packages = out / "Packages"
    packages.mkdir()
    records = {}
    for target in args.targets:
        print("Building", target, flush=True)
        log = out / (target + ".log")
        env = dict(os.environ, GG_OUTPUT=str(out), GG_TARGET=target)
        cmd = [str(editor), "-batchmode", "-quit", "-projectPath", str(project),
               "-buildTarget", TARGETS[target], "-logFile", str(log), "-executeMethod", "DuelBuild.BuildRelease"]
        proc = subprocess.run(cmd, cwd=project, env=env)
        require(proc.returncode == 0, "Unity failed. See " + str(log))
        result = json.loads((out / (target + ".json")).read_text(encoding="utf-8-sig"))
        require(result["errors"] == 0 and result["result"] == "Succeeded" and result["version"] == VERSION, str(result))
        archive = web(project, out / "go-ghost", packages) if target == "Web" else desktop(project, out / target, target, packages)
        records[target] = {**result, "file": archive.name, "sha256": sha(archive.read_bytes()), "zipBytes": archive.stat().st_size}
        (packages / "release.json").write_text(json.dumps(records, indent=2))
        print(records[target], flush=True)


if __name__ == "__main__":
    main()
