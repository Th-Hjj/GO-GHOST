"""On Apple Silicon, sign a fresh copy of an extracted GO GHOST package.
Only --notarize-profile submits the signed .app to Apple. No credentials in this script.
"""
import argparse
from hashlib import sha256
import json
from pathlib import Path
import platform
import plistlib
import subprocess


def run(*args):
    subprocess.run(args, check=True)


def inspect_player(folder):
    app = folder / "GO GHOST.app"
    contents = app / "Contents"
    info = plistlib.loads((contents / "Info.plist").read_bytes())
    if (info.get("CFBundleIdentifier") != "com.thhong.goghost" or
            not (folder / "README.txt").is_file() or not (folder / "Licenses").is_dir()):
        raise ValueError("Use the extracted GO GHOST Apple Silicon package folder.")
    main = contents / "MacOS" / info["CFBundleExecutable"]
    native = []
    for item in sorted(contents.rglob("*")):
        if item.is_symlink():
            raise ValueError(f"Review new symlink before signing: {item}")
        if item.is_file():
            with item.open("rb") as f:
                header = f.read(8)
            if header[:4].hex() in ("cffaedfe", "cafebabe", "cafebabf", "cefaedfe", "feedface", "feedfacf"):
                if header.hex() != "cffaedfe0c000001" or not (item.stat().st_mode & 0o111):
                    raise ValueError(f"Expected executable arm64 Mach-O: {item}")
                native.append(item)
    if main not in native:
        raise ValueError("Missing main executable.")
    native.remove(main)
    return app, native


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("package", type=Path, help="Extracted folder containing GO GHOST.app, README.txt and Licenses")
    parser.add_argument("output", type=Path, help="Fresh directory outside the extracted folder")
    parser.add_argument("--identity", required=True, help="Developer ID Application certificate name")
    parser.add_argument("--entitlements", type=Path, required=True, help="Reviewed Hardened Runtime entitlements for Unity Mono")
    parser.add_argument("--notarize-profile", help="Submit to Apple with this notarytool Keychain profile")
    args = parser.parse_args()
    if platform.system() != "Darwin" or platform.machine() != "arm64":
        parser.error("Run natively on an Apple Silicon Mac with Xcode command-line tools.")
    if not args.identity.startswith("Developer ID Application: "):
        parser.error("A Developer ID Application certificate is required.")
    rights = plistlib.loads(args.entitlements.read_bytes())
    if not isinstance(rights, dict) or rights.get("com.apple.security.get-task-allow"):
        parser.error("Use distribution entitlements without debugger access.")
    source, out = args.package.resolve(), args.output.resolve()
    if out.exists() or source in out.parents:
        parser.error("Use a fresh output folder outside the input package.")
    inspect_player(source)
    out.mkdir(parents=True)
    dest = out / source.name
    run("ditto", source, dest)
    app, native = inspect_player(dest)
    sign = ["codesign", "--force", "--timestamp", "--options", "runtime", "--sign", args.identity]
    for binary in native:
        run(*sign, binary)
    run(*sign, "--entitlements", args.entitlements.resolve(), app)
    run("codesign", "--verify", "--deep", "--strict", "--verbose=2", app)
    if args.notarize_profile:
        upload = out / "notary-submission.zip"
        run("ditto", "-c", "-k", "--keepParent", app, upload)
        response = subprocess.check_output(["xcrun", "notarytool", "submit", upload, "--keychain-profile",
                                            args.notarize_profile, "--wait", "--output-format", "json"])
        (out / "notary.json").write_bytes(response)
        if json.loads(response).get("status") != "Accepted":
            raise RuntimeError("Apple did not accept this app. Review notary.json and the notarytool log.")
        run("xcrun", "stapler", "staple", app)
        run("xcrun", "stapler", "validate", app)
        run("spctl", "--assess", "--type", "execute", "--verbose=2", app)
    tag = "notarized" if args.notarize_profile else "signed-only"
    archive = out / f"{source.name} - {tag}.zip"
    run("ditto", "-c", "-k", "--keepParent", dest, archive)
    print(sha256(archive.read_bytes()).hexdigest(), archive.name)


if __name__ == "__main__":
    main()
