"""
Friday yapay zeka laboratuvarı sayfası: ölçüm sonuçlarını (bench geçmişi, niyet modeli, konuşma tanıma, uyandırma
kelimesi, model karşılaştırması) tek bir HTML sayfasında grafiklerle toplar.

Girdi: bench/history.csv, training/intent/report.json, training/lab/results/*.json
Çıktı: docs/laboratuvar/index.html (tek dosya, internet gerektirmez)
Kullanım: python -I build_report.py
"""
import csv
import json
import pathlib

HERE = pathlib.Path(__file__).resolve().parent
ROOT = HERE.parents[1]
RESULTS = HERE / "results"
OUTPUT = ROOT / "docs" / "laboratuvar" / "index.html"


def load(path):
    return json.loads(path.read_text(encoding="utf-8")) if path.exists() else None


def history():
    rows = []
    with (ROOT / "bench" / "history.csv").open(encoding="utf-8") as stream:
        for row in csv.DictReader(stream):
            if row["model"] == "friday-smart":
                rows.append({"tarih": row["tarih"], "dogru": int(row["dogru"]), "toplam": int(row["toplam"]),
                             "p90": float(row["ilk_soz_p90_sn"]), "medyan": float(row["ilk_soz_medyan_sn"])})
    return rows


def main():
    data = {
        "history": history(),
        "intent": load(ROOT / "training" / "intent" / "report.json"),
        "intentEval": load(RESULTS / "intent-eval.json"),
        "wer": load(RESULTS / "wer.json"),
        "wake": load(RESULTS / "wakeword.json"),
        "models": load(RESULTS / "models.json"),
        "benchIntent": (load(RESULTS / "bench-intent.json") or {}).get("satirlar"),
        "benchIntent_note": (load(RESULTS / "bench-intent.json") or {}).get("not"),
    }
    html = TEMPLATE.replace("/*DATA*/null", json.dumps(data, ensure_ascii=False))
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    OUTPUT.write_text(html, encoding="utf-8")
    print(OUTPUT)


TEMPLATE = r"""<!DOCTYPE html>
<html lang="tr">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Friday · Yapay Zeka Laboratuvarı</title>
<style>
.viz-root {
  color-scheme: light;
  --surface-0: #f6f6f4; --surface-1: #ffffff; --border: #e4e4e0;
  --text-primary: #191919; --text-secondary: #666666; --grid: #ececec; --axis: #bdbdbd;
  --series-1: #257de0; --series-2: #f47230; --series-3: #00b894; --accent: #257de0;
}
@media (prefers-color-scheme: dark) {
  :root:where(:not([data-theme="light"])) .viz-root {
    color-scheme: dark;
    --surface-0: #111111; --surface-1: #191919; --border: #2c2c2c;
    --text-primary: #efefef; --text-secondary: #9c9c9c; --grid: #262626; --axis: #4a4a4a;
    --series-1: #338ced; --series-2: #e76624; --series-3: #00a888; --accent: #338ced;
  }
}
:root[data-theme="dark"] .viz-root {
  color-scheme: dark;
  --surface-0: #111111; --surface-1: #191919; --border: #2c2c2c;
  --text-primary: #efefef; --text-secondary: #9c9c9c; --grid: #262626; --axis: #4a4a4a;
  --series-1: #338ced; --series-2: #e76624; --series-3: #00a888; --accent: #338ced;
}
* { box-sizing: border-box; }
body { margin: 0; }
.viz-root { background: var(--surface-0); color: var(--text-primary); font: 15px/1.55 system-ui, -apple-system, "Segoe UI", sans-serif; min-height: 100vh; }
main { max-width: 1080px; margin: 0 auto; padding: 40px 24px 80px; }
header h1 { font-size: 30px; margin: 0 0 6px; letter-spacing: -0.01em; }
header p { color: var(--text-secondary); margin: 0; max-width: 760px; }
h2 { font-size: 20px; margin: 48px 0 6px; }
h2 + p, .lede { color: var(--text-secondary); margin: 0 0 16px; max-width: 800px; }
.tiles { display: grid; grid-template-columns: repeat(auto-fit, minmax(190px, 1fr)); gap: 12px; margin-top: 28px; }
.tile { background: var(--surface-1); border: 1px solid var(--border); border-radius: 12px; padding: 16px 18px; }
.tile .value { font-size: 28px; font-weight: 650; font-variant-numeric: tabular-nums; }
.tile .label { color: var(--text-secondary); font-size: 13px; }
.card { background: var(--surface-1); border: 1px solid var(--border); border-radius: 12px; padding: 18px 20px; margin-top: 12px; }
.card h3 { font-size: 15px; margin: 0 0 2px; }
.card .sub { color: var(--text-secondary); font-size: 13px; margin: 0 0 10px; }
.grid2 { display: grid; grid-template-columns: repeat(auto-fit, minmax(420px, 1fr)); gap: 12px; }
svg text { fill: var(--text-secondary); font-size: 12px; font-family: inherit; }
svg .value-label { fill: var(--text-primary); font-weight: 600; }
.legend { display: flex; gap: 16px; flex-wrap: wrap; font-size: 13px; color: var(--text-secondary); margin: 4px 0 6px; }
.legend span::before { content: ""; display: inline-block; width: 10px; height: 10px; border-radius: 3px; margin-right: 6px; background: var(--c); vertical-align: -1px; }
table { border-collapse: collapse; width: 100%; font-size: 13px; font-variant-numeric: tabular-nums; }
th, td { text-align: left; padding: 6px 8px; border-bottom: 1px solid var(--border); }
th { color: var(--text-secondary); font-weight: 600; }
td.num, th.num { text-align: right; }
details { margin-top: 8px; font-size: 13px; color: var(--text-secondary); }
.tip { position: fixed; pointer-events: none; background: var(--surface-1); color: var(--text-primary); border: 1px solid var(--border); border-radius: 8px; padding: 6px 10px; font-size: 13px; box-shadow: 0 4px 16px rgba(0,0,0,.12); display: none; z-index: 10; }
.pipe { display: flex; flex-wrap: wrap; gap: 8px; align-items: stretch; margin-top: 12px; }
.stage { flex: 1 1 140px; background: var(--surface-1); border: 1px solid var(--border); border-radius: 10px; padding: 10px 12px; position: relative; }
.stage b { display: block; font-size: 14px; }
.stage small { color: var(--text-secondary); }
.stage.own { border-color: var(--accent); box-shadow: inset 0 0 0 1px var(--accent); }
.stage .tag { position: absolute; top: -9px; right: 10px; background: var(--accent); color: #fff; font-size: 11px; padding: 0 6px; border-radius: 6px; }
.note { font-size: 13px; color: var(--text-secondary); margin-top: 8px; }
footer { margin-top: 56px; color: var(--text-secondary); font-size: 13px; }
</style>
</head>
<body>
<div class="viz-root">
<main>
<header>
  <h1>Friday · Yapay Zeka Laboratuvarı</h1>
  <p>Friday tamamen bu bilgisayarda çalışan Türkçe bir sesli asistan. Bu sayfa hangi modellerin kullanıldığını, ikisinin
  burada nasıl eğitildiğini ve her parçanın nasıl ölçüldüğünü gösterir. Bütün sayılar yerel ölçümlerden üretildi.</p>
  <div class="tiles" id="tiles"></div>
</header>

<h2>Sistem: dinlemeden konuşmaya</h2>
<p>Mavi çerçeveli iki model bu projede sıfırdan eğitildi; diğerleri hazır açık modeller. Hiçbir adım internete gitmez.</p>
<div class="pipe">
  <div class="stage own"><span class="tag">kendi modelim</span><b>Uyandırma kelimesi</b><small>"Hey Friday" · openWakeWord mimarisi · 839 KB · CPU</small></div>
  <div class="stage"><b>Konuşma tanıma</b><small>Whisper Large v3 Turbo (q5) · whisper.cpp · GPU (Vulkan)</small></div>
  <div class="stage own"><span class="tag">kendi modelim</span><b>Niyet modeli</b><small>Gereken aracı tahmin eder · TF-IDF + lojistik regresyon · int8 · 3,2 MB · CPU</small></div>
  <div class="stage"><b>Dil modeli</b><small>Google Gemma 4 12B (Q4) · Ollama · araç çağırma</small></div>
  <div class="stage"><b>93 araç</b><small>hatırlatıcı, dosyalar, takvim, ekran, görme (Gemma 4 e4b)…</small></div>
  <div class="stage"><b>Ses</b><small>Coqui XTTS v2 sinir ağı sesi · yedeği Piper</small></div>
</div>

<h2>1 · Kendi eğittiğim niyet modeli</h2>
<p id="intent-lede"></p>
<div class="grid2">
  <div class="card"><h3>Model seçimi: iki model, aynı test</h3><p class="sub">Eğitimde hiç görülmemiş dolaylı cümlelerde doğru araç, modelin ilk 3 tahmininde mi</p><div id="selection"></div></div>
  <div class="card"><h3>Gereken araç dil modeline gidiyor mu?</h3><p class="sub">Cümlede gereken araç, Gemma'ya gönderilen araçların içinde mi (kapsama)</p><div id="coverage"></div></div>
</div>
<div class="grid2">
  <div class="card"><h3>Sinir ağının eğitim eğrisi</h3><p class="sub">Doğrulama setinde doğru tahmin oranı, tur tur (erken durdurma)</p><div id="curve"></div></div>
  <div class="card"><h3>Nicemleme (quantization)</h3><p class="sub">Lojistik regresyon ağırlıkları 32 bit ondalıktan 8 bit tamsayıya</p><div id="quant"></div></div>
</div>
<div class="grid2">
  <div class="card"><h3>En sık karışan araçlar</h3><p class="sub">Test setinde modelin ilk tahmini yanlışken</p><div id="confusions"></div></div>
  <div class="card" id="endtoend-card"><h3>Friday'in tamamında etkisi</h3><p class="sub">205 soruluk uçtan uca test, Gemma 4 12B ile</p><div id="endtoend"></div></div>
</div>

<h2>2 · Uçtan uca ölçüm düzeneği</h2>
<p>Her değişiklikten sonra Friday gerçek cevap hattıyla (hafıza, araçlar, dil modeli) yüzlerce soruda sınanır. Test seti
büyüdükçe doğruluk korunmalı.</p>
<div class="grid2">
  <div class="card"><h3>Doğruluk</h3><p class="sub">Geçen soruların oranı, ölçüm turu başına</p><div id="accuracy"></div></div>
  <div class="card"><h3>Test setinin büyüklüğü</h3><p class="sub">Soru sayısı, ölçüm turu başına</p><div id="size"></div></div>
</div>
<div class="card" id="models-card"><h3>Neden 12B? Aynı testte iki Gemma 4 modeli</h3><p class="sub">Doğruluk ve ilk sözün gecikmesi (p90, saniye)</p><div class="grid2" id="models"></div></div>

<h2>3 · Konuşma tanıma doğruluğu</h2>
<p id="wer-lede"></p>
<div class="card"><h3>Kelime hata oranı (WER, düşük daha iyi)</h3><p class="sub">Friday'in ipucu sözlüğüyle ve ipucusuz</p><div id="wer"></div></div>

<h2>4 · Kendi eğittiğim uyandırma kelimesi</h2>
<p id="wake-lede"></p>
<div class="card"><h3>Eşik değerine göre yakalama oranı</h3><p class="sub">Sentetik "Hey Friday" kayıtlarında</p><div id="wake"></div></div>

<footer>Friday · E:\Github\Friday · Sayfa training/lab/build_report.py ile ölçüm dosyalarından üretildi.</footer>
</main>
<div class="tip" id="tip"></div>
</div>
<script>
const DATA = /*DATA*/null;
const NS = "http://www.w3.org/2000/svg";
const pct = v => (v * 100).toLocaleString("tr-TR", { maximumFractionDigits: 1 }) + "%";
const num = (v, d = 2) => v.toLocaleString("tr-TR", { maximumFractionDigits: d });
const tip = document.getElementById("tip");
function showTip(e, html) { tip.innerHTML = html; tip.style.display = "block"; tip.style.left = (e.clientX + 14) + "px"; tip.style.top = (e.clientY + 14) + "px"; }
function hideTip() { tip.style.display = "none"; }
function el(name, attrs, parent) { const n = document.createElementNS(NS, name); for (const k in attrs) n.setAttribute(k, attrs[k]); if (parent) parent.appendChild(n); return n; }
function legend(host, items) { const d = document.createElement("div"); d.className = "legend"; items.forEach(([label, color]) => { const s = document.createElement("span"); s.style.setProperty("--c", color); s.textContent = label; d.appendChild(s); }); host.appendChild(d); }
function tile(value, label) { const t = document.createElement("div"); t.className = "tile"; t.innerHTML = `<div class="value">${value}</div><div class="label">${label}</div>`; document.getElementById("tiles").appendChild(t); }

// Gruplanmış çubuk grafik: groups = [{label, values:[...]}], series = [[ad, renk], ...]
function bars(host, groups, series, opts = {}) {
  const W = 480, H = opts.height || 240, L = 62, B = 46, T = 14, R = 8;
  const max = opts.max || Math.max(...groups.flatMap(g => g.values)) * 1.12;
  if (series.length > 1) legend(host, series);
  const svg = el("svg", { viewBox: `0 0 ${W} ${H}`, width: "100%", role: "img" }, host);
  const y = v => T + (H - T - B) * (1 - v / max);
  for (let i = 0; i <= 4; i++) { const v = max * i / 4; el("line", { x1: L, x2: W - R, y1: y(v), y2: y(v), stroke: "var(--grid)" }, svg); el("text", { x: L - 6, y: y(v) + 4, "text-anchor": "end" }, svg).textContent = opts.format ? opts.format(v) : num(v, 1); }
  const gw = (W - L - R) / groups.length, bw = Math.min(34, (gw - 16) / series.length - 2);
  groups.forEach((g, gi) => {
    const x0 = L + gi * gw + (gw - (bw + 2) * series.length) / 2;
    g.values.forEach((v, si) => {
      const x = x0 + si * (bw + 2), top = y(v), h = Math.max(1, y(0) - top);
      const path = `M${x},${y(0)} V${top + 4} Q${x},${top} ${x + 4},${top} H${x + bw - 4} Q${x + bw},${top} ${x + bw},${top + 4} V${y(0)} Z`;
      el("path", { d: path, fill: series[si][1] }, svg);
      const hit = el("rect", { x: x - 1, y: T, width: bw + 2, height: H - T - B, fill: "transparent" }, svg);
      hit.addEventListener("mousemove", e => showTip(e, `<b>${g.label}</b><br>${series[si][0]}: ${opts.format ? opts.format(v) : num(v)}`));
      hit.addEventListener("mouseleave", hideTip);
      if (opts.labels !== false) el("text", { x: x + bw / 2, y: top - 4, "text-anchor": "middle", class: "value-label" }, svg).textContent = opts.format ? opts.format(v) : num(v);
    });
    const label = el("text", { x: L + gi * gw + gw / 2, y: H - B + 18, "text-anchor": "middle" }, svg); label.textContent = g.label;
    if (g.sub) el("text", { x: L + gi * gw + gw / 2, y: H - B + 33, "text-anchor": "middle" }, svg).textContent = g.sub;
  });
  el("line", { x1: L, x2: W - R, y1: y(0), y2: y(0), stroke: "var(--axis)" }, svg);
}

// Tek seri çizgi grafik: points = [{x: etiket, y: değer}]
function line(host, points, opts = {}) {
  const W = 480, H = 220, L = 52, B = 30, T = 14, R = 12;
  const lo = opts.min ?? Math.min(...points.map(p => p.y)), hi = opts.max ?? Math.max(...points.map(p => p.y));
  const svg = el("svg", { viewBox: `0 0 ${W} ${H}`, width: "100%", role: "img" }, host);
  const x = i => L + (W - L - R) * (points.length === 1 ? 0.5 : i / (points.length - 1));
  const y = v => T + (H - T - B) * (1 - (v - lo) / (hi - lo || 1));
  for (let i = 0; i <= 4; i++) { const v = lo + (hi - lo) * i / 4; el("line", { x1: L, x2: W - R, y1: y(v), y2: y(v), stroke: "var(--grid)" }, svg); el("text", { x: L - 6, y: y(v) + 4, "text-anchor": "end" }, svg).textContent = opts.format ? opts.format(v) : num(v, 1); }
  const ticks = opts.ticks || [0, points.length - 1];
  ticks.forEach(i => { el("text", { x: x(i), y: H - 10, "text-anchor": i === 0 ? "start" : i === points.length - 1 ? "end" : "middle" }, svg).textContent = points[i].x; });
  el("path", { d: points.map((p, i) => `${i ? "L" : "M"}${x(i)},${y(p.y)}`).join(" "), fill: "none", stroke: opts.color || "var(--series-1)", "stroke-width": 2, "stroke-linejoin": "round" }, svg);
  const cross = el("line", { y1: T, y2: H - B, stroke: "var(--axis)", "stroke-dasharray": "3 3", opacity: 0 }, svg);
  const dot = el("circle", { r: 4.5, fill: opts.color || "var(--series-1)", stroke: "var(--surface-1)", "stroke-width": 2, opacity: 0 }, svg);
  const last = points[points.length - 1];
  el("circle", { cx: x(points.length - 1), cy: y(last.y), r: 4, fill: opts.color || "var(--series-1)", stroke: "var(--surface-1)", "stroke-width": 2 }, svg);
  el("text", { x: x(points.length - 1) - 6, y: y(last.y) - 10, "text-anchor": "end", class: "value-label" }, svg).textContent = opts.format ? opts.format(last.y) : num(last.y);
  const hit = el("rect", { x: L, y: T, width: W - L - R, height: H - T - B, fill: "transparent" }, svg);
  hit.addEventListener("mousemove", e => {
    const box = svg.getBoundingClientRect(); const px = (e.clientX - box.left) * W / box.width;
    const i = Math.max(0, Math.min(points.length - 1, Math.round((px - L) / (W - L - R) * (points.length - 1))));
    cross.setAttribute("x1", x(i)); cross.setAttribute("x2", x(i)); cross.setAttribute("opacity", 1);
    dot.setAttribute("cx", x(i)); dot.setAttribute("cy", y(points[i].y)); dot.setAttribute("opacity", 1);
    showTip(e, `<b>${points[i].x}</b><br>${opts.name || ""} ${opts.format ? opts.format(points[i].y) : num(points[i].y)}${points[i].extra ? "<br>" + points[i].extra : ""}`);
  });
  hit.addEventListener("mouseleave", () => { hideTip(); cross.setAttribute("opacity", 0); dot.setAttribute("opacity", 0); });
}

function table(host, head, rows) {
  const t = document.createElement("table");
  t.innerHTML = "<thead><tr>" + head.map(h => `<th class="${h.num ? "num" : ""}">${h.label}</th>`).join("") + "</tr></thead><tbody>" +
    rows.map(r => "<tr>" + r.map((c, i) => `<td class="${head[i].num ? "num" : ""}">${c}</td>`).join("") + "</tr>").join("") + "</tbody>";
  host.appendChild(t);
}

const S1 = "var(--series-1)", S2 = "var(--series-2)", S3 = "var(--series-3)";
const H = DATA.history, last = H[H.length - 1];
const I = DATA.intent, E = DATA.intentEval;
tile(`${last.dogru}/${last.toplam}`, "uçtan uca testte geçen soru");
if (E) tile(`${pct(E.test.anahtar_sozcuk_kapsama)} → ${pct(E.test.birlesik_kapsama)}`, "dolaylı isteklerde doğru aracın modele gitmesi");
if (I) tile(`${num(I.examples.train_without_augmentation + I.examples.valid + I.examples.test, 0)}`, `Gemma'nın ürettiği etiketli cümle · ${I.classes} sınıf`);
if (DATA.wer) tile(pct(Math.min(...DATA.wer.sonuclar.filter(r => r.gurultu === "temiz").map(r => r.wer_ipuculu))), "temiz seste kelime hata oranı");
if (DATA.wake) tile(pct(DATA.wake.yakalama), `"Hey Friday" yakalama · saatte ${num(DATA.wake.saatte_yanlis)} yanlış uyanma`);

if (I) {
  document.getElementById("intent-lede").textContent =
    `Friday her soruda 93 aracın hepsini dil modeline gönderemez (bağlamın yarısı dolar, cevap 1 sn gecikir); yalnızca gerekenleri seçer. ` +
    `Eskiden bu seçim elle yazılmış anahtar sözcüklerle yapılıyordu ve "makarnayı ocağa koydum, on dakika sonra haber ver" gibi dolaylı istekleri kaçırıyordu. ` +
    `Gemma 4 12B öğretmen olarak ${num(I.examples.train_without_augmentation + I.examples.valid + I.examples.test, 0)} etiketli Türkçe cümle üretti (bilgi damıtma). ` +
    `Aynı özelliklerle (karakter n-gramları, sözcükler, sözcük ikilileri) iki model eğitildi: ${num(I.neural.parameters / 1e6, 1)} milyon parametreli fastText tarzı bir sinir ağı (${I.neural.device}, ${num(I.neural.seconds, 0)} sn) ` +
    `ve TF-IDF + lojistik regresyon (düzenlileştirme gücü C doğrulama setinde seçildi). Test cümleleri ayrı üretildi ve hiçbir modelin eğitiminde görülmedi. ` +
    `Testte daha iyi çıkan lojistik regresyon int8'e nicemlenip Friday'e yerleştirildi; anahtar sözcüklerle birlikte çalışıyor.`;
  const N = I.neural, Lr = I.linear;
  bars(document.getElementById("selection"), [
    { label: "Sinir ağı", sub: `${num(N.parameters / 1e6, 1)} M parametre`, values: [N.test.top1, N.test.top3] },
    { label: "Lojistik regresyon", sub: `C = ${num(Lr.C, 0)} · Friday'de`, values: [Lr.test_int8.top1, Lr.test_int8.top3] }],
    [["İlk tahmin doğru", S1], ["İlk 3 tahminde", S2]], { max: 1, format: pct });
  table(document.getElementById("selection"), [{ label: "C (lojistik regresyon)", num: 1 }, { label: "Doğrulama, ilk tahmin", num: 1 }],
    Lr.selection.map(s => [num(s.C, 0), pct(s.valid_top1)]));
  line(document.getElementById("curve"), N.curve.map(c => ({ x: `${c.epoch}. tur`, y: c.valid_top1, extra: `kayıp ${num(c.loss, 3)}` })),
    { min: 0, max: 1, format: pct, name: "doğrulama:", ticks: [0, Math.floor(N.curve.length / 2), N.curve.length - 1] });
}
if (E) {
  const sets = [["test", "Dolaylı istekler", "yeni üretim, eğitimde yok"], ["insan", "İnsan yazımı", "anahtar sözcükler bunlara göre yazıldı"]].filter(s => E[s[0]]);
  bars(document.getElementById("coverage"), sets.map(([k, label, sub]) => ({ label, sub, values: [E[k].anahtar_sozcuk_kapsama, E[k].model_top3, E[k].birlesik_kapsama] })),
    [["Anahtar sözcükler", S1], ["Niyet modeli (ilk 3)", S2], ["Birlikte (Friday'de)", S3]], { max: 1, format: pct });
  const t = E.test;
  document.getElementById("coverage").insertAdjacentHTML("beforeend", `<p class="note">Birlikte kullanınca modele giden araç sayısı ortalama ${num(t.anahtar_sozcuk_ort_arac, 1)} → ${num(t.birlesik_ort_arac, 1)}; araç gerektirmeyen sohbette ortalama ${num(t.sohbette_eklenen_ort_arac, 2)} gereksiz araç ekleniyor. Bir tahmin ${num(t.tahmin_mikrosaniye, 0)} mikrosaniye sürüyor.</p>`);
}
if (I) {
  const Q = I.linear;
  bars(document.getElementById("quant"), [
    { label: "Model dosyası", values: [Q.size_float_mb, Q.size_int8_mb] }], [["32 bit", S1], ["8 bit (Friday'deki)", S2]], { format: v => num(v, 1) + " MB", height: 200 });
  table(document.getElementById("quant"), [{ label: "Test" }, { label: "32 bit", num: 1 }, { label: "8 bit", num: 1 }],
    [["İlk tahmin doğru", pct(Q.test_float.top1), pct(Q.test_int8.top1)], ["İlk 3 tahminde", pct(Q.test_float.top3), pct(Q.test_int8.top3)]]);
  document.getElementById("quant").insertAdjacentHTML("beforeend", `<p class="note">Dosya ${num(Q.size_float_mb / Q.size_int8_mb, 1)} kat küçüldü, doğruluk neredeyse hiç değişmedi.</p>`);
  table(document.getElementById("confusions"), [{ label: "Gereken" }, { label: "Modelin tahmini" }, { label: "Kez", num: 1 }],
    I.confusions.slice(0, 8).map(c => [c.gold, c.guess, c.count]));
  document.getElementById("confusions").insertAdjacentHTML("beforeend", `<p class="note">Hataların çoğunda model "araç gerekmez" (yok) diyor. O zaman Friday hiçbir şey eklemez; anahtar sözcükler ve her soruda giden çekirdek araçlar devrede kalır. Yani bu hatalar zarar vermez, yalnızca kazanç getirmez.</p>`);
}

const ticks = [0, Math.floor(H.length / 2), H.length - 1];
line(document.getElementById("accuracy"), H.map(h => ({ x: h.tarih.slice(5, 10).split("-").reverse().join("."), y: h.dogru / h.toplam, extra: `${h.dogru}/${h.toplam} soru` })),
  { min: 0.9, max: 1, format: pct, name: "doğruluk:", ticks });
line(document.getElementById("size"), H.map(h => ({ x: h.tarih.slice(5, 10).split("-").reverse().join("."), y: h.toplam })),
  { min: 0, format: v => num(v, 0), name: "soru:", ticks, color: S2 });

if (DATA.benchIntent) {
  table(document.getElementById("endtoend"), [{ label: "" }, { label: "Doğru", num: 1 }, { label: "İlk söz p90", num: 1 }, { label: "Boş dönüp yinelenen", num: 1 }],
    DATA.benchIntent.map(r => [r.ad, `${r.dogru}/${r.toplam}`, num(r.p90, 2) + " sn", r.yinelenen]));
  document.getElementById("endtoend").insertAdjacentHTML("beforeend", `<p class="note">${DATA.benchIntent_note || ""}</p>`);
} else document.getElementById("endtoend-card").style.display = "none";

if (DATA.models) {
  const M = DATA.models;
  const host = document.getElementById("models");
  const a = document.createElement("div"), b = document.createElement("div"); host.append(a, b);
  bars(a, M.map(m => ({ label: m.ad, sub: `${m.dogru}/${m.toplam}`, values: [m.dogru / m.toplam] })), [["Doğruluk", S1]], { max: 1, format: pct, height: 220 });
  bars(b, M.map(m => ({ label: m.ad, values: [m.p90] })), [["İlk söz p90 (sn)", S2]], { format: v => num(v, 2) + " sn", height: 220 });
} else document.getElementById("models-card").style.display = "none";

if (DATA.wer) {
  const W = DATA.wer;
  document.getElementById("wer-lede").textContent =
    `${W.cumle} gerçekçi Türkçe komut iki farklı Piper sesiyle okutuldu, bir kez de üzerine gürültü eklendi (yaklaşık 10 dB). ` +
    `Friday'in Whisper'ı (${W.calisma}) her kaydı Friday'in ipucu sözlüğüyle ve ipucusuz yazıya döktü. 1 saniyelik ses ${num(W.gercek_zaman_carpani * 1000, 0)} milisaniyede çözülüyor. ` +
    `Sentetik ses gerçek mikrofondan kolaydır; sayılar karşılaştırma içindir.`;
  bars(document.getElementById("wer"), W.sonuclar.map(r => ({ label: r.ses, sub: r.gurultu, values: [r.wer_ipucusuz, r.wer_ipuculu] })),
    [["İpucusuz", S1], ["Friday'in ipucuyla", S2]], { format: pct });
}

if (DATA.wake) {
  const K = DATA.wake;
  document.getElementById("wake-lede").textContent =
    `"Hey Friday" için hazır model yoktu. ${num(K.pozitif, 0)} sentetik "Hey Friday" kaydı, ${num(K.tuzak, 0)} benzer sesli tuzak ("Hey Ferhat", "fırında", "see you on Friday"…) ve ${num(K.konusma, 0)} sıradan konuşma ile ` +
    `openWakeWord mimarisinde bir model eğitildi. Yanlış uyanma ${num(K.gercek_saat, 1)} saatlik gerçek seste ölçüldü: saatte ${num(K.saatte_yanlis)} kez. Model 839 KB ve CPU'da çalışıyor.`;
  line(document.getElementById("wake"), K.esikler.map(e => ({ x: `eşik ${num(e.esik, 1)}`, y: e.yakalama, extra: `saatte ${num(e.saatte_yanlis)} yanlış uyanma` })),
    { min: 0.9, max: 1, format: pct, name: "yakalama:", ticks: [0, K.esikler.length - 1] });
}
</script>
</body>
</html>
"""

if __name__ == "__main__":
    main()
