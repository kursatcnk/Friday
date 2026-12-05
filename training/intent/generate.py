"""
Öğretmen modelden (Gemma 4 12B, yerel Ollama) etiketli Türkçe eğitim verisi üretir: her araç için bir kullanıcının sesli
asistana söyleyebileceği cümleler. Bilgi damıtma (knowledge distillation): büyük modelin bilgisi küçük bir modele aktarılır.

Çıktı: data/<parti>.jsonl satırları {"text": ..., "label": ..., "batch": ...}
  egitim-a  doğrudan + günlük dil (eğitim)
  egitim-b  dolaylı ihtiyaç (eğitim)
  egitim-c  dolaylı ihtiyaç, farklı kişilerin ağzından (eğitim)
  test      dolaylı ihtiyaç, ayrı üretim (yalnızca ölçüm; eğitimde hiç görülmez)

Kullanım: python -I generate.py [--host http://127.0.0.1:11435] [--model gemma4:12b] [--workers 4]
"""
import argparse
import concurrent.futures
import json
import pathlib
import random
import re
import sys
import urllib.request
import zlib

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
from tools import tools  # noqa: E402

HERE = pathlib.Path(__file__).resolve().parent
DATA = HERE / "data"

STYLES = {
    "egitim-a": (40, 0.9, "Yarısı doğrudan istek ya da komut olsun (\"…aç\", \"…kaç\", \"…ekle\"). Yarısı günlük konuşma dilinde olsun: "
                         "küçük harf, noktalama yok, devrik cümle, \"ya\", \"şey\", \"bi\" gibi sözler; bazıları \"Friday\" diye hitap etsin. "
                         "Kısa ve uzun cümleler karışık olsun."),
    "egitim-b": (30, 1.0, "Her cümle ihtiyacı DOLAYLI anlatsın: kullanıcı aracın adını ya da açıklamadaki sözcükleri kullanmasın, "
                         "durumunu ya da derdini anlatsın (ör. zamanlayıcı yerine \"makarnayı ocağa koydum on dakika sonra haber ver\")."),
    "egitim-c": (30, 1.0, "Her cümleyi farklı biri söylesin (öğrenci, anne, emekli, yazılımcı, esnaf, sporcu…) ve ihtiyacını kendi "
                         "hayatından DOLAYLI anlatsın; aracın adını kullanmasın. Kısa, konuşma dilinde, sesle söylenmiş gibi olsun."),
    "test": (25, 1.1, "Her cümle ihtiyacı DOLAYLI ve beklenmedik bir durumdan anlatsın; günlük hayattan çok farklı sahneler kullan "
                     "(iş, okul, ev, yolculuk, aile). Aracın adını ve açıklamadaki sözcükleri kullanma."),
}

# Araç gerektirmeyen sohbet ve görüş soruları ("yok" etiketi): model bunları kendi bilgisiyle cevaplar.
FREE_TOPICS = ["selamlaşma ve hal hatır", "fıkra, şaka, bilmece isteme", "felsefi ve kişisel görüş soruları", "tavsiye ve motivasyon",
               "Friday'in kendisi hakkında sorular", "teşekkür, onay, kısa tepkiler (tamam, sağ ol, harika)",
               "matematik dışı genel sohbet ve hayal gücü soruları", "dil ve kelime oyunları, şiir ya da hikâye yazdırma"]


def ask(host, model, prompt, temperature, seed):
    body = json.dumps({
        "model": model, "stream": False, "think": False,
        "messages": [{"role": "user", "content": prompt}],
        "options": {"temperature": temperature, "seed": seed, "num_ctx": 3072, "num_predict": 1800},
    }).encode("utf-8")
    request = urllib.request.Request(host.rstrip("/") + "/api/chat", body, {"Content-Type": "application/json"})
    with urllib.request.urlopen(request, timeout=600) as response:
        return json.loads(response.read())["message"]["content"]


def lines(text):
    found = []
    for line in text.splitlines():
        line = re.sub(r"^\s*(?:\d+[.)-]|[-*•])\s*", "", line).strip().strip('"“”\'')
        if 3 <= len(line) <= 160 and not line.endswith(":") and "araç" not in line.lower():
            found.append(line)
    return found


def tool_prompt(name, description, count, style):
    return (f"Bir Türkçe sesli asistanın \"{name}\" adlı aracı var. Aracın işi: {description}\n\n"
            f"Bu aracın kullanılmasını gerektiren, bir kullanıcının asistana SESLİ söyleyebileceği {count} farklı Türkçe cümle yaz. {style}\n"
            "Cümleler birbirinin tekrarı olmasın, farklı durumlar ve farklı sözcükler kullan. "
            "Yalnızca cümleleri yaz: her satıra bir cümle, numara, açıklama ya da başlık yok.")


def free_prompt(topic, count, style):
    return (f"Bir Türkçe sesli asistana kullanıcının söyleyebileceği {count} farklı cümle yaz. Konu: {topic}. "
            "Bu cümleler hiçbir araç (saat, hava durumu, internet, dosya, hatırlatma, müzik, hesap…) gerektirmesin; asistan kendi "
            f"bilgisiyle sohbet ederek cevaplayabilsin. {style}\nYalnızca cümleleri yaz: her satıra bir cümle, numara ya da açıklama yok.")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--host", default="http://127.0.0.1:11435")
    parser.add_argument("--model", default="gemma4:12b")
    parser.add_argument("--workers", type=int, default=4)
    parser.add_argument("--batches", default=",".join(STYLES), help="Üretilecek partiler, virgülle")
    args = parser.parse_args()

    DATA.mkdir(exist_ok=True)
    jobs = []
    wanted = args.batches.split(",")
    for batch, (count, temperature, style) in ((b, STYLES[b]) for b in wanted):
        for index, (name, description) in enumerate(tools().items()):
            jobs.append((batch, name, tool_prompt(name, description, count, style), temperature, zlib.crc32(f"{batch}{index}".encode()) & 0xFFFF))
        for index, topic in enumerate(FREE_TOPICS):
            jobs.append((batch, "yok", free_prompt(topic, count, style), temperature, 9000 + index + len(batch)))

    random.Random(1).shuffle(jobs)
    outputs = {batch: (DATA / f"{batch}.jsonl").open("w", encoding="utf-8") for batch in wanted}
    done = 0

    def run(job):
        batch, label, prompt, temperature, seed = job
        return batch, label, lines(ask(args.host, args.model, prompt, temperature, seed))

    with concurrent.futures.ThreadPoolExecutor(args.workers) as pool:
        for future in concurrent.futures.as_completed([pool.submit(run, job) for job in jobs]):
            try:
                batch, label, found = future.result()
            except Exception as error:  # noqa: BLE001 - tek bir istek düşerse diğerleri sürsün
                print("HATA", error, flush=True)
                continue
            for text in found:
                outputs[batch].write(json.dumps({"text": text, "label": label, "batch": batch}, ensure_ascii=False) + "\n")
            outputs[batch].flush()
            done += 1
            print(f"{done}/{len(jobs)} {batch} {label} {len(found)}", flush=True)

    for output in outputs.values():
        output.close()


if __name__ == "__main__":
    main()
