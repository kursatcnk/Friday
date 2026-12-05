"""
İnsan yazımı test seti: yönlendirici birim testlerindeki doğal söyleyişler ve beklenen araçlar (RoutingCoverageTests,
ToolBudgetTests). Anahtar sözcük listeleri bu cümlelere göre ayarlandığı için onlar bu sette avantajlıdır; asıl adil
karşılaştırma, hiçbir yöntemin görmediği "test" partisidir. Çıktı: data/insan.jsonl
"""
import json
import pathlib
import re

HERE = pathlib.Path(__file__).resolve().parent
TESTS = HERE.parents[1] / "tests" / "Friday.UnitTests"
ROW = re.compile(r'\[InlineData\("((?:[^"\\]|\\.)*)", "([a-z_]+)"\)\]')

rows = []
for name in ("RoutingCoverageTests.cs", "ToolBudgetTests.cs"):
    text = (TESTS / name).read_text(encoding="utf-8")
    rows += [{"text": sentence.replace('\\"', '"'), "label": tool} for sentence, tool in ROW.findall(text)]

(HERE / "data").mkdir(exist_ok=True)
with (HERE / "data" / "insan.jsonl").open("w", encoding="utf-8") as output:
    for row in rows:
        output.write(json.dumps(row, ensure_ascii=False) + "\n")
print(len(rows), "cümle")
