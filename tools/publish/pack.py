"""Makes the zip that players download: pack.py <build folder> <zip to make> [folder with ModLoader's release zip]"""

import sys
import zipfile
from pathlib import Path


def main() -> None:
    build = Path(sys.argv[1])
    with zipfile.ZipFile(sys.argv[2], "w", zipfile.ZIP_DEFLATED) as release:
        release.write(build / "Ballistics.Mod.dll", "Mods/Ballistics.Mod.dll")
        release.write(build / "Ballistics.Core.dll", "UserLibs/Ballistics.Core.dll")
        for name in ["Install Ballistics.bat", "Uninstall Ballistics.bat"]:
            # Windows needs its own line endings, whatever machine packs the zip.
            lines = (Path("installer") / name).read_bytes().splitlines()
            release.writestr(name, b"\r\n".join(lines) + b"\r\n", zipfile.ZIP_DEFLATED)

        loader_folder = Path(sys.argv[3])
        for loader_zip in loader_folder.glob("ModLoader-*.zip"):
            with zipfile.ZipFile(loader_zip) as loader:
                for name in ["Plugins/ModLoader.Mod.dll", "UserLibs/ModLoader.Core.dll", "Uninstall ModLoader.bat"]:
                    release.writestr("ModLoader/" + name, loader.read(name), zipfile.ZIP_DEFLATED)


if __name__ == "__main__":
    main()
