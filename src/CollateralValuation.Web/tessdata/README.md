# Модели Tesseract

`rus`, `tgk` (таджикский), `eng`, `osd` — из пакетов tesseract-ocr-* (Ubuntu, Apache License 2.0).
Копируются рядом с приложением при сборке (см. CollateralValuation.Web.csproj).

Более точные (и в ~3 раза более медленные) модели — `tessdata_best`:
https://github.com/tesseract-ocr/tessdata_best — скачайте `rus/tgk/eng.traineddata` и замените файлы здесь.
