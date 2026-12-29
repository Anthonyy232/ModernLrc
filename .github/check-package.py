import sys
from pathlib import Path
from xml.etree import ElementTree
from zipfile import ZipFile

(package_path,) = sys.argv[1:]
frameworks = ElementTree.parse("Directory.Build.props").findtext(".//TargetFrameworks")
with ZipFile(package_path) as package:
    for source in ("LICENSE", "src/ModernLrc/README.md", "assets/icon.png"):
        path = Path(source)
        if package.read(path.name) != path.read_bytes():
            sys.exit(f"Package does not contain the current {source}")

    for framework in frameworks.split(";"):
        for extension in ("dll", "xml"):
            entry = f"lib/{framework}/ModernLrc.{extension}"
            if not package.getinfo(entry).file_size:
                sys.exit(f"Empty package entry: {entry}")

    manifest = ElementTree.fromstring(package.read("ModernLrc.nuspec"))
    for dependency in manifest.findall(".//{*}dependency"):
        sys.exit(f"Unexpected runtime dependency: {dependency.get('id')}")
