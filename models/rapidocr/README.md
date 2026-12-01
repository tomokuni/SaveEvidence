# 文字認識（RapidOCR）のモデル

文字認識のエンジンに **RapidOCR（ONNX Runtime）** を選ぶときに読むモデルと辞書を置くフォルダーである。

**このフォルダーの中身はリポジトリへコミットしない**（ONNX が 1 ファイル 16 MB あり、GitHub の 100 MB/ファイル制限と
リポジトリの肥大化を避ける。 `.gitignore` が `README.md` 以外を無視する）。

## 置くファイル

| ファイル名 | 用途 | 目安のサイズ |
| --- | --- | --- |
| `ch_PP-OCRv5_det_mobile.onnx` | 文字の位置を検出する（DB） | 4.8 MB |
| `ch_PP-OCRv5_rec_mobile.onnx` | 検出した行の文字を認識する（CTC） | 16.6 MB |
| `ppocrv5_dict.txt` | 認識の辞書（1 行 1 文字） | 74 KB |

ファイル名は `RapidOcrModelFiles`（EsUtil の `EsUtil.Feature.TextRecognition.RapidOcr`）が単一所有する。
**この 3 つが揃っているときだけ** RapidOCR を選べる（無い場合、設定画面で選ぶと「利用できない」と表示される）。

## 取得

PP-OCRv5 の配布物（RapidAI / RapidOCR）から取得する。

```powershell
$base = 'https://www.modelscope.cn/models/RapidAI/RapidOCR/resolve/master/onnx/PP-OCRv5'
Invoke-WebRequest "$base/ch_PP-OCRv5_det_mobile.onnx" -OutFile 'ch_PP-OCRv5_det_mobile.onnx'
Invoke-WebRequest "$base/ch_PP-OCRv5_rec_mobile.onnx" -OutFile 'ch_PP-OCRv5_rec_mobile.onnx'
Invoke-WebRequest 'https://www.modelscope.cn/models/RapidAI/RapidOCR/resolve/master/paddleocr/ppocrv5_dict.txt' -OutFile 'ppocrv5_dict.txt'
```

配布物の版を上げるときは、**3 つのファイルを同じ版へ揃える**（検出と認識の版が混ざると認識率が落ちる）。

## ビルドへの反映

`Directory.Build.targets` が、このフォルダーにファイルがある場合だけアプリの出力（`models/rapidocr`）と
`publish` の成果物へ写す。 無い場合は何も写さない（Windows の OCR だけで動く）。
