"""Verify Quiver's pinned inputs and emit a deterministic, partial CycloneDX 1.5 inventory.

Only the checked distribution and the selected runtime dependencies are covered.
No game files are read. Scanning and Sigstore verification are separate CI steps.
"""
import argparse
import hashlib
import json
from pathlib import Path
import re
import uuid
from urllib.request import urlopen
from zipfile import ZipFile


ROOT = Path(__file__).resolve().parents[1]
REPO = "https://github.com/KaustubhLall/Quiver"
GAME_LIBS = {"Steamworks.NET", "SharpDX", "SharpDX.DirectInput"}


def sha(data):
    return hashlib.sha256(data).hexdigest()


def hashes(digest):
    return [{"alg": "SHA-256", "content": digest}]


def check_pins(text, downloads):
    """Check URL and digest pairs in both the working tree and published installer."""
    pairs = re.findall(r"""['"](https://[^'"]+)['"][^'"]*?['"]([a-fA-F0-9]{64})['"]""", text)
    expected = sorted((d["url"], d["sha256"]) for d in downloads.values())
    if (sorted((url, digest.lower()) for url, digest in pairs) != expected
            or text.count("https://") != len(expected)):
        raise ValueError("Installer or build download pins differ from security/dependencies.json")
    for d in downloads.values():
        if "entry" in d and d["entry"] not in text:
            raise ValueError("NuGet library path changed: " + d["entry"])


def download(item, folder):
    url = item["url"]
    if not url.startswith(("https://github.com/", "https://api.nuget.org/v3-flatcontainer/")):
        raise ValueError("Unapproved distribution source")
    filename = url.rsplit("/", 1)[-1]
    if not re.fullmatch(r"[A-Za-z0-9._-]+\.(zip|nupkg)", filename):
        raise ValueError("Invalid download filename")
    destination = folder / filename
    if destination.is_symlink():
        raise ValueError("Refusing symlink " + filename)
    if not destination.exists():
        with urlopen(url, timeout=90) as response:
            if not response.url.startswith("https://"):
                raise ValueError("Insecure redirect")
            data = response.read(100 * 1024 * 1024 + 1)
        if sha(data) != item["sha256"]:
            raise ValueError("Unexpected or oversized download: " + filename)
        with destination.open("xb") as output:
            output.write(data)
    elif sha(destination.read_bytes()) != item["sha256"]:
        raise ValueError("Cache digest mismatch: " + filename)
    print("Verified", filename, item["sha256"])
    return destination


def inventory(config, release, folder):
    downloads = config["downloads"]
    versions = config["nuget"]
    check_pins((ROOT / config["script"]).read_text(encoding="utf-8-sig"), downloads)
    if sha(release.read_bytes()) != config["sha256"]:
        raise ValueError("Unexpected release ZIP digest")
    with ZipFile(release) as archive:
        if sorted(archive.namelist()) != config["files"]:
            raise ValueError("Unexpected ZIP contents")
        if "Setup.ps1" in config["files"]:
            check_pins(archive.read("Setup.ps1").decode("utf-8-sig"), downloads)
        files = {name: sha(archive.read(name)) for name in config["files"]}
        if files[config["binary"]] != config["binarySha256"]:
            raise ValueError("Release binary digest mismatch")

    tag = config["tag"]
    product = {
        "type": "application", "name": config["name"], "version": tag.split("v", 1)[1],
        "hashes": hashes(config["sha256"]),
        "description": "Release ZIP, selected dependencies and external prerequisites. "
                       "Native and transitive coverage is incomplete.",
        "externalReferences": [
            {"type": "distribution", "url": f"{REPO}/releases/download/{tag}/{config['zip']}"},
            {"type": "vcs", "url": f"{REPO}/tree/{tag}"},
        ],
        "components": [{"type": "file", "name": name, "hashes": hashes(digest)}
                       for name, digest in files.items()]
    }
    components = []
    folder.mkdir(exist_ok=True, parents=True)
    for name, item in downloads.items():
        path = download(item, folder)
        component = {
            "type": "library", "name": name, "version": item["version"],
            "externalReferences": [{"type": "distribution", "url": item["url"],
                                    "hashes": hashes(item["sha256"])}],
        }
        if "entry" in item:
            if versions[name] != item["version"]:
                raise ValueError("Advisory version differs from package pin: " + name)
            with ZipFile(path) as package:
                digest = sha(package.read(item["entry"]))
            component["hashes"] = hashes(digest)
            component["purl"] = f"pkg:nuget/{name}@{versions[name]}"
            if name == "Mono.Cecil":
                if files["Mono.Cecil.dll"] != digest:
                    raise ValueError("Bundled Mono.Cecil.dll differs from NuGet")
                component["description"] = "Bundled DLL from the build-time NuGet package."
            else:
                component["description"] = ("First-run replacement DLL for the original 2.5.302 "
                                            "copies in TF.EX, TF.Replay and TF.State.")
        else:
            component["hashes"] = hashes(item["sha256"])
            component["description"] = "Separate first-run ZIP download."
            if name == "FortRise":
                component["components"] = fort_libraries(path, versions, downloads)
        components.append(component)

    for name in sorted(GAME_LIBS):
        components.append({"type": "library", "name": name, "version": versions[name],
                           "description": "Installed with TowerFall. Assembly name and version "
                                          "are advisory search hints, not verified NuGet identities."})
    return {"bomFormat": "CycloneDX", "specVersion": "1.5", "version": 1,
            "metadata": {"component": product}, "components": components}


def fort_libraries(path, versions, downloads):
    """Confirm the checked NuGet versions against FortRise's own dependency manifest."""
    libraries = []
    with ZipFile(path) as archive:
        manifest = json.loads(archive.read("FortRise/FortRise.deps.json"))
        for name in sorted(versions.keys() - GAME_LIBS - downloads.keys()):
            version = versions[name]
            if f"{name}/{version}" not in manifest["libraries"]:
                raise ValueError("Missing dependency in FortRise manifest: " + name)
            dll = "0Harmony" if name == "Lib.Harmony.Thin" else name
            digest = sha(archive.read("FortRise/" + dll + ".dll"))
            libraries.append({"type": "library", "name": name, "version": version,
                              "purl": f"pkg:nuget/{name}@{version}", "hashes": hashes(digest)})
    return libraries


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("--zip", required=True, type=Path)
    cli.add_argument("--downloads", required=True, type=Path)
    cli.add_argument("--out", required=True, type=Path)
    args = cli.parse_args()
    pins = json.loads(Path(__file__).with_name("dependencies.json").read_text(encoding="utf-8"))
    bom = inventory(pins, args.zip, args.downloads)
    # A distinct, repeatable CycloneDX serial for every inventory revision.
    content = json.dumps(bom, sort_keys=True, separators=(",", ":")).encode()
    bom["serialNumber"] = uuid.uuid5(uuid.NAMESPACE_URL, REPO + "/sbom/" + sha(content)).urn
    args.out.parent.mkdir(exist_ok=True, parents=True)
    args.out.write_text(json.dumps(bom, indent=2) + "\n", encoding="utf-8", newline="\n")
    print("Verified", pins["zip"], pins["sha256"], "and wrote", args.out)
