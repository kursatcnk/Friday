"""
Friday niyet modeli: bir cümleden hangi aracın gerektiğini tahmin eder.

İki model aynı özelliklerle eğitilip ayrı üretilmiş (eğitimde hiç görülmemiş) test cümlelerinde karşılaştırılır:
  1. fastText tarzı sinir ağı (PyTorch, GPU): gömme torbası (128 boyut) -> 512 nöronlu gizli katman -> softmax
  2. TF-IDF + çok sınıflı lojistik regresyon (scikit-learn); düzenlileştirme gücü C doğrulama setinde seçilir
Testte daha iyi çıkan lojistik regresyondur; Friday onu int8'e nicemlenmiş (quantization) hâliyle C#'ta çalıştırır.

Özellikler: cümle -> küçük harf -> karakter 3/4/5-gramları + sözcükler + sözcük ikilileri -> FNV-1a ile 32.768 kova.

Kullanım: python -I train.py  (data/*.jsonl okur; ../../src/Friday.Infrastructure/Models/intent.bin, report.json ve golden.json yazar)
"""
import json
import pathlib
import random
import struct
import time

import numpy as np
import torch
from scipy import sparse
from sklearn.feature_extraction.text import TfidfTransformer
from sklearn.linear_model import LogisticRegression
from torch import nn

HERE = pathlib.Path(__file__).resolve().parent
DATA = HERE / "data"
MODEL_PATH = HERE.parents[1] / "src" / "Friday.Infrastructure" / "Models" / "intent.bin"
REPORT_PATH = HERE / "report.json"

BUCKETS = 1 << 15
DIM = 128
HIDDEN = 512
DROPOUT = 0.5
SEED = 7
FOLD = str.maketrans("çğıöşüâîû", "cgiosuaiu")
TRAIN_BATCHES = ("egitim-a", "egitim-b", "egitim-c")


# --- Özellikler (Friday.Core/IntentModel.cs ile birebir aynı olmalı) ---------------------------------------------

def normalize(text):
    text = text.replace("I", "ı").replace("İ", "i").lower()
    return " ".join("".join(c if c.isalnum() else " " for c in text).split())


def fnv(text):
    value = 0x811C9DC5
    for byte in text.encode("utf-8"):
        value = ((value ^ byte) * 0x01000193) & 0xFFFFFFFF
    return value


def features(text):
    norm = normalize(text)
    if not norm:
        return []
    padded = f" {norm} "
    grams = [f"c{padded[i:i + n]}" for n in (3, 4, 5) for i in range(len(padded) - n + 1)]
    words = norm.split()
    grams += [f"w{word}" for word in words]
    grams += [f"b{a} {b}" for a, b in zip(words, words[1:])]
    return [fnv(gram) % BUCKETS for gram in grams]


# --- Veri ------------------------------------------------------------------------------------------------------

def load(batch):
    return [(row["text"], row["label"]) for row in map(json.loads, (DATA / f"{batch}.jsonl").read_text(encoding="utf-8").splitlines())]


def dedupe(rows, seen):
    kept = []
    for text, label in rows:
        key = normalize(text)
        if key and key not in seen:
            seen.add(key)
            kept.append((text, label))
    return kept


def augment(rows, rng):
    """Yazarken Türkçe karakter kullanmayanlar için: örneklerin bir kısmının ASCII'ye katlanmış kopyası."""
    return rows + [(normalize(text).translate(FOLD), label) for text, label in rows if rng.random() < 0.3]


def scores(probabilities, gold):
    ranked = np.argsort(-probabilities, axis=1)
    return {"top1": float(np.mean(ranked[:, 0] == gold)), "top3": float(np.mean([g in r[:3] for g, r in zip(gold, ranked)]))}


# --- Model 1: fastText tarzı sinir ağı ---------------------------------------------------------------------------

class Net(nn.Module):
    def __init__(self, classes):
        super().__init__()
        self.embedding = nn.EmbeddingBag(BUCKETS, DIM, mode="mean")
        self.hidden = nn.Linear(DIM, HIDDEN)
        self.dropout = nn.Dropout(DROPOUT)
        self.out = nn.Linear(HIDDEN, classes)

    def forward(self, flat, offsets):
        return self.out(self.dropout(torch.relu(self.hidden(self.embedding(flat, offsets)))))


def batches(encoded, size, device, rng=None):
    order = list(range(len(encoded)))
    if rng:
        rng.shuffle(order)
    for start in range(0, len(order), size):
        chunk = [encoded[i] for i in order[start:start + size]]
        offsets = np.cumsum([0] + [len(ids) for ids, _ in chunk[:-1]])
        yield (torch.tensor(np.concatenate([ids for ids, _ in chunk]), device=device), torch.tensor(offsets, device=device),
               torch.tensor([label for _, label in chunk], device=device))


def neural(train, valid, test, index, rng):
    device = "cuda" if torch.cuda.is_available() else "cpu"
    encode = lambda rows: [(np.array(features(text) or [0], dtype=np.int64), index[label]) for text, label in rows]  # noqa: E731
    encoded_train, encoded_valid, encoded_test = encode(train), encode(valid), encode(test)
    model = Net(len(index)).to(device)
    optimizer = torch.optim.AdamW(model.parameters(), lr=3e-3, weight_decay=1e-4)
    loss_fn = nn.CrossEntropyLoss(label_smoothing=0.1)

    def predict(encoded):
        model.eval()
        with torch.no_grad():
            result = np.concatenate([torch.softmax(model(flat, offsets), -1).cpu().numpy() for flat, offsets, _ in batches(encoded, 512, device)])
        model.train()
        return result

    curve, best, best_state, patience, started = [], -1.0, None, 0, time.time()
    for epoch in range(1, 61):
        total, count = 0.0, 0
        for flat, offsets, gold in batches(encoded_train, 64, device, rng):
            optimizer.zero_grad()
            loss = loss_fn(model(flat, offsets), gold)
            loss.backward()
            optimizer.step()
            total += loss.item() * len(gold)
            count += len(gold)
        accuracy = scores(predict(encoded_valid), np.array([label for _, label in encoded_valid]))["top1"]
        curve.append({"epoch": epoch, "loss": round(total / count, 4), "valid_top1": round(accuracy, 4)})
        print("sinir ağı", curve[-1], flush=True)
        if accuracy > best:
            best, patience, best_state = accuracy, 0, {key: value.detach().clone() for key, value in model.state_dict().items()}
        else:
            patience += 1
            if patience >= 8:
                break
    model.load_state_dict(best_state)
    return {
        "parameters": int(sum(value.numel() for value in model.parameters())),
        "device": torch.cuda.get_device_name(0) if device == "cuda" else "cpu",
        "seconds": round(time.time() - started, 1),
        "curve": curve,
        "valid_top1": round(best, 4),
        "test": scores(predict(encoded_test), np.array([label for _, label in encoded_test])),
    }


# --- Model 2: TF-IDF + lojistik regresyon (Friday'de çalışan) ----------------------------------------------------

def counts(rows):
    built = sparse.lil_matrix((len(rows), BUCKETS), dtype=np.float32)
    for row, (text, _) in enumerate(rows):
        for bucket in features(text) or [0]:
            built[row, bucket] += 1
    return built.tocsr()


def quantize(weights):
    scale = np.maximum(np.abs(weights).max(axis=1), 1e-8) / 127.0
    return np.round(weights / scale[:, None]).astype(np.int8), scale.astype(np.float32)


def linear_forward(text, idf, q, scale, bias):
    """Nicemlenmiş modelle tahmin; IntentModel.Predict ile aynı hesap."""
    found = {}
    for bucket in features(text) or [0]:
        found[bucket] = found.get(bucket, 0) + 1
    ids = np.array(sorted(found))
    x = np.array([(1 + np.log(found[i])) * idf[i] for i in ids], dtype=np.float64)
    x /= np.linalg.norm(x)
    logits = (q[:, ids].astype(np.float64) @ x) * scale + bias
    exp = np.exp(logits - logits.max())
    return exp / exp.sum()


def save(labels, idf, q, scale, bias):
    MODEL_PATH.parent.mkdir(parents=True, exist_ok=True)
    with MODEL_PATH.open("wb") as stream:
        stream.write(b"FIL1")
        stream.write(struct.pack("<2i", BUCKETS, len(labels)))
        for label in labels:
            raw = label.encode("utf-8")
            stream.write(struct.pack("<i", len(raw)) + raw)
        stream.write(idf.astype("<f4").tobytes())
        stream.write(scale.astype("<f4").tobytes())
        stream.write(bias.astype("<f4").tobytes())
        stream.write(q.tobytes())


def main():
    rng = random.Random(SEED)
    torch.manual_seed(SEED)
    seen = set()
    test = dedupe(load("test"), seen)
    train_all = dedupe([row for batch in TRAIN_BATCHES for row in load(batch)], seen)
    rng.shuffle(train_all)
    cut = len(train_all) // 10
    valid, train = train_all[:cut], augment(train_all[cut:], rng)
    labels = sorted({label for _, label in train_all})
    index = {label: i for i, label in enumerate(labels)}
    test = [(text, label) for text, label in test if label in index]
    gold_valid = np.array([index[label] for _, label in valid])
    gold_test = np.array([index[label] for _, label in test])

    net = neural(train, valid, test, index, rng)

    started = time.time()
    tfidf = TfidfTransformer(sublinear_tf=True)
    x_train = tfidf.fit_transform(counts(train))
    x_valid, x_test = tfidf.transform(counts(valid)), tfidf.transform(counts(test))
    y_train = [index[label] for _, label in train]
    selection, best = [], None
    for c in (1.0, 3.0, 10.0, 30.0):
        candidate = LogisticRegression(max_iter=500, C=c).fit(x_train, y_train)
        accuracy = scores(candidate.predict_proba(x_valid), gold_valid)["top1"]
        selection.append({"C": c, "valid_top1": round(accuracy, 4)})
        print("lojistik regresyon", selection[-1], flush=True)
        if best is None or accuracy > best[0]:
            best = (accuracy, candidate)
    linear = best[1]
    linear_seconds = time.time() - started
    assert list(linear.classes_) == list(range(len(labels)))
    float_test = scores(linear.predict_proba(x_test), gold_test)

    idf = tfidf.idf_.astype(np.float32)
    q, scale = quantize(linear.coef_)
    bias = linear.intercept_.astype(np.float32)
    quantized = np.stack([linear_forward(text, idf, q, scale, bias) for text, _ in test])
    int8_test = scores(quantized, gold_test)
    save(labels, idf, q, scale, bias)

    confusions = {}
    for (_, label), probability in zip(test, quantized):
        guess = labels[int(np.argmax(probability))]
        if guess != label:
            confusions[(label, guess)] = confusions.get((label, guess), 0) + 1

    # C# ile birebir aynı sonucu verdiğini doğrulamak için örnek tahminler (birim testi okur)
    golden = [{"text": text, "label": labels[int(np.argmax(p))], "probability": round(float(np.max(p)), 5)}
              for (text, _), p in list(zip(test, quantized))[:40]]
    (HERE / "golden.json").write_text(json.dumps(golden, ensure_ascii=False, indent=1), encoding="utf-8")

    report = {
        "examples": {"train": len(train), "train_without_augmentation": len(train_all) - cut, "valid": len(valid), "test": len(test)},
        "classes": len(labels),
        "neural": net,
        "linear": {
            "parameters": int(linear.coef_.size + linear.intercept_.size),
            "seconds": round(linear_seconds, 1),
            "selection": selection,
            "C": linear.C,
            "test_float": float_test,
            "test_int8": int8_test,
            "size_float_mb": round((linear.coef_.size + bias.size + idf.size) * 4 / 1e6, 2),
            "size_int8_mb": round(MODEL_PATH.stat().st_size / 1e6, 2),
        },
        "confusions": [{"gold": gold, "guess": guess, "count": count} for (gold, guess), count in sorted(confusions.items(), key=lambda item: -item[1])[:15]],
        "per_class_examples": {label: sum(1 for _, l in train_all if l == label) for label in labels},
    }
    REPORT_PATH.write_text(json.dumps(report, ensure_ascii=False, indent=1), encoding="utf-8")
    print(json.dumps({"neural": net["test"], "linear_float": float_test, "linear_int8": int8_test, "size_mb": report["linear"]["size_int8_mb"], "C": linear.C}))


if __name__ == "__main__":
    main()
