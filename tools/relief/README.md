# 地形データの再生成

ゲームには変換済みの `Hormuz.Unity/Assets/Passage/Resources/Relief.bytes` を同梱しています。以下はデータを作り直す場合の手順です。Python 3.12 と curl を使い、リポジトリのルートで実行します。

```powershell
py -3.12 -m venv Verification/DEM/venv
$python = 'Verification/DEM/venv/Scripts/python.exe'
& $python -m pip install -r tools/relief/requirements.txt
& $python tools/relief/sources.py
& $python tools/relief/bake.py
& $python tools/relief/check_edges.py
```

1. [AWS の Copernicus GLO-30 公開版](https://copernicus-dem-30m.s3.amazonaws.com/readme.html) の `tileList.txt` と GeoTIFF を `Verification/DEM` にキャッシュします。[入力 33 枚の SHA-256](sha256.txt) が一致することを確認してください。公開版の更新などでハッシュが異なるときはそのまま変換を続けず、差分を確認します。
2. `Voyage.cs` の案内線から 60 km 以内にかかるタイルを選び、`Coast.Project` と同じ球面方位正距図法で海岸線を投影します。陸上の格子点を緯度経度へ逆変換し、元の 1 秒角格子から双線形補間します。配布元が重複行・列を除いた東端と南端では、隣のファイルから補間に必要な点を読みます。
3. 陸上を 1 m 単位で丸め、最低 1 m とします。海の符号は 0 です。描画時の海中頂点は水面下 6 m に置きます。海岸線と DSM の不一致により一部に平地や段差が生じます。海図と座礁判定は従来どおり Natural Earth を使います。
4. 圧縮済みタイルの共有辺を全数照合します。収録版では 834 タイル、1,383 組の共有辺、最大高 2,063 m です。Unity の PlayMode `ReliefTests` でも既知点の高さ、海陸、異なる LOD の共有辺、早送りとリセット時の読み込みを検査します。

## 格納形式

整数はリトルエンディアンです。先頭の `DEM1` に続いて格子間隔、タイル一辺の区間数、タイル数を 32 bit 整数で記録します。各タイルは東・北方向のタイル番号、圧縮長の 32 bit 整数 3 個と gzip データです。展開後は南西から北へ 193 行、各行は西から東へ符号付き 16 bit 整数 193 個です。行頭は高さ、以降は前の頂点との差分です。隣接タイルで端の頂点を共有します。

## 出典

[Copernicus DEM](https://doi.org/10.5270/ESA-c5d3d65) · [配布条件と出典表記](https://dataspace.copernicus.eu/explore-data/data-collections/copernicus-contributing-missions/collections-description/COP-DEM)

> produced using Copernicus WorldDEM-30 © DLR e.V. 2010-2014 and © Airbus Defence and Space GmbH 2014-2018 provided under COPERNICUS by the European Union and ESA; all rights reserved.
