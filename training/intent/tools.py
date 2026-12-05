"""Friday'in araç adlarını ve açıklamalarını kaynak koddan okur (Tool("ad", "açıklama", ...))."""
import pathlib
import re

ROOT = pathlib.Path(__file__).resolve().parents[2]
PATTERN = re.compile(r'Tool\("([a-z_]+)",\s*\$?"((?:[^"\\]|\\.)*)"')


def tools():
    found = {}
    for path in sorted((ROOT / "src" / "Friday.Infrastructure").glob("*.cs")):
        for name, description in PATTERN.findall(path.read_text(encoding="utf-8")):
            found.setdefault(name, description.replace('\\"', '"'))
    return found


if __name__ == "__main__":
    for name, description in tools().items():
        print(name, "|", description[:90])
