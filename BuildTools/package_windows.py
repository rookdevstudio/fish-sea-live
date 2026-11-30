"""Package the built Unity player and its browser controls into one Windows executable."""

import argparse
import os
import subprocess
import tempfile
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--node", type=Path, required=True, help="Official Node.js Windows x64 executable")
    parser.add_argument("--node-license", type=Path, required=True, help="LICENSE matching the Node.js executable")
    parser.add_argument("--output", type=Path, default=Path("Builds/FISH_SEA_LIVE_WINDOWS.exe"))
    args = parser.parse_args()
    project = Path(__file__).resolve().parents[1]
    game = project / "Builds/Windows"
    output = args.output.resolve()
    output.parent.mkdir(parents=True, exist_ok=True)
    runtime = game / "FishSeaLive_Data/Managed/Assembly-CSharp.dll"
    assert b"ApplyViewScale" in runtime.read_bytes(), "Build the updated Windows player first."
    assert "Copyright Node.js contributors" in args.node_license.read_text(encoding="utf-8")
    framework = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319"

    with tempfile.TemporaryDirectory(prefix="fish-sea-", dir=output.parent) as temp:
        work = Path(temp)
        payload = work / "game.payload"
        result = work / output.name
        with ZipFile(payload, "w", ZIP_DEFLATED, compresslevel=4) as bundle:
            for file in sorted(game.rglob("*")):
                relative = file.relative_to(game)
                if file.is_file() and "DontShip" not in relative.parts[0]:
                    bundle.write(file, "Game/" + relative.as_posix())
            for file in ("server.js", "host/index.html", "host/host.js", "host/host.css"):
                bundle.write(project / "Bridge" / file, "Bridge/" + file)
            bundle.write(args.node, "Runtime/node.exe")
            bundle.write(args.node_license, "Runtime/Node-LICENSE.txt")
            bundle.write(project / "Docs/ASSET_CREDITS_AND_LICENSES.md", "Game/ASSET_CREDITS_AND_LICENSES.md")
            bundle.write(project / "README_START_HERE_TAMIL.md", "Game/README_START_HERE_TAMIL.md")
        with ZipFile(payload) as bundle:
            assert bundle.testzip() is None
            assert bundle.read("Game/FishSeaLive_Data/Managed/Assembly-CSharp.dll") == runtime.read_bytes()
            assert b"cameraZoomPercent" in bundle.read("Bridge/host/index.html")
            assert b"cameraZoom" in bundle.read("Bridge/server.js")
        subprocess.run([
            str(framework/"csc.exe"), "/nologo", "/target:winexe", "/platform:x64", "/optimize+",
            "/out:"+str(result), "/resource:"+str(payload)+",FishSeaLive.Payload",
            "/reference:System.IO.Compression.dll", "/reference:System.IO.Compression.FileSystem.dll",
            "/reference:System.Windows.Forms.dll", str(project/"BuildTools/FishSeaLauncher.cs"),
        ], check=True)
        os.replace(result, output)
    print(f"{output} ({output.stat().st_size:,} bytes)")


if __name__ == "__main__":
    main()
