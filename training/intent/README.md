# Niyet modeli

Friday her soruda 93 aracın hepsini dil modeline gönderemez; `ToolRouter` gerekenleri seçer. Anahtar sözcükler doğrudan
istekleri yakalar ("10 dakika zamanlayıcı kur"), dolaylı olanları kaçırır ("makarnayı ocağa koydum, on dakika sonra haber
ver"). Bu klasör, eksik kalanları tahmin eden küçük bir modeli üretir. Model `src/Friday.Infrastructure/Models/intent.bin`
dosyasıdır; Friday onu `IntentModel` ile CPU'da çalıştırır (bir tahmin ~0,1 ms).

## Adımlar

Python: `D:\Friday\tools\xtts-env\Scripts\python.exe -I` (PyTorch, scikit-learn kurulu). Ollama 11435'te çalışıyor olmalı.

1. `generate.py`: Gemma 4 12B öğretmen olarak her araç için Türkçe cümleler üretir (bilgi damıtma). Partiler:
   `egitim-a` (doğrudan ve günlük dil), `egitim-b` ve `egitim-c` (dolaylı), `test` (dolaylı, ayrı üretim; eğitimde hiç
   kullanılmaz), ayrıca araç gerektirmeyen sohbet için `yok` etiketi. Yaklaşık 40 dakika sürer.
2. `export_human.py`: yönlendirici birim testlerindeki insan yazımı cümleleri `data/insan.jsonl`'e yazar.
3. `train.py`: aynı özelliklerle (karakter 3/4/5-gramları, sözcükler, sözcük ikilileri; 32.768 kovaya FNV-1a)
   fastText tarzı bir sinir ağı ve TF-IDF + lojistik regresyon eğitir, ayrı test setinde karşılaştırır. Testte daha
   iyi çıkan lojistik regresyon int8'e nicemlenip `intent.bin`'e yazılır. `report.json` sonuçları, `golden.json` C# ile
   birebir aynı hesaplandığını doğrulayan örnekleri (birim testi okur) tutar.
4. `dotnet run --project bench/Friday.Bench -c Release -- --intent-eval training/intent/data/test.jsonl training/intent/data/insan.jsonl`:
   anahtar sözcükler, model ve ikisi birlikte araç kapsamasını ölçer; eşik taramasını da yazar.

## Laboratuvar sayfası

`training/lab/build_report.py` bütün ölçümleri (`results/*.json`, `bench/history.csv`, `report.json`) tek bir sayfada
toplar: `docs/laboratuvar/index.html` (internetsiz açılır).
