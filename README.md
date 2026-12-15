# Hormuz Passage

カーグ島沖から民間タンカーでペルシャ湾、ホルムズ海峡、オマーン湾を進み、アラビア海側のゴール線を越える1人用の3D航海ゲームです。船は全長300 m、幅50 mを基準にしています。実際の航海や訓練には使えません。

## 出航

Unity Hub で `Hormuz.Unity` をプロジェクトとして追加し、Unity **6000.5.5f1** で開きます。`Assets/Passage/Hormuz3D.unity` を開いて Play を押し、Game ビューをクリックしてください。編集時はシーンに `Hormuz Passage` があり、Play 時に船・景観・カメラ・計器が生成されます。Build Settings に登録したシーンはこの1つです。描画には Built-in Render Pipeline を使います。

1. カーグ島沖で最初の案内点を向き、停船状態で始まります。**Wを約2秒押す**と機関指令がほぼ最大になります。離した後も設定は維持され、船はゆっくり加速します。
2. 右上は北固定の簡易海図です。中央の琥珀色の矢印が自船、水色の線がゲーム用の案内です。HEADING を NEXT の方位に近づけます。北が0°、東が90°です。舵を戻してからもしばらく回頭します。リングは中心から10・20・30海里（1 NM = 1,852 m）です。
3. 岬を回ったら外洋に向かいます。左上はゴール線までの直線距離です。金色のゴール線を外洋方向へ横切ると **Passage complete**、陸と接触すると **Aground** で終了します。

| 操作 | 効果 |
| --- | --- |
| W / S または ↑ / ↓ | 機関指令を増減。負の指令で制動してから後進 |
| Space | 機関を中立にして惰性航行 |
| A / D または ← / → | 左舵・右舵。離すと徐々に中央へ |
| 1 / 2 / 3 / 4 | シミュレーション時間を 1 / 30 / 300 / 1200 倍に切り替え。初期値は1倍 |
| 右ドラッグ / ホイール | 視点を回転 / ズーム |
| C / R | 船尾側にカメラを戻す / 出航状態に戻す |
| M | 北固定の全体マップを開閉。表示中も航行・操船は継続 |
| T | 航行を一時停止して出航日時を編集。左右で項目を選び、上下で変更。Enter で再出航、Esc でキャンセル |

時計は全区間 **UTC+04:00** 固定です。初期値は 2026 年 6 月 21 日 08:00 で、1900〜2099 年の日時を分単位で選べます。R は直近に決定した日時・出航地点に戻し、航跡と商船の位置もリセットします。日時の設定は Play 中のみ保持します。TRAVEL が途中で解除された場合も、実際に進んだシミュレーション時間に合わせて時計、太陽、空と照明、商船が進みます。太陽は投影中心での季節と時刻に基づく簡易表現です。

全体マップでは琥珀色の矢印が自船と船首方位、サーモン色の矢印が架空の商船、水色の線が案内航路、金色の線がゴールです。商船の記号が他船や海岸と重なるときは、近くの海上に矢印を表示し、実際の船位を示す点と引き出し線で結びます。VIA ROUTE は現在地から次の案内点を経由し、最終区間とゴール線の交点まで進む場合の概算距離です。通常画面左上のゴール線までの直線距離とは異なります。航路を大きく外れて地図の範囲外に出ると、矢印は地図の端に表示されます。

[全体マップ](docs/voyage-route.png) · [旋回中の航跡](docs/voyage-turn.png) · [夜間の出航地点](docs/voyage-night.png)

案内点から1 km以内を通るか、航路中心から左右6 km以内で案内点の通過線を前進方向に越えると、NEXT が進みます。曲がり角の内側を回ったときも、案内点から6 km以内で次の区間に近づき、次の区間の方位から30°以内の方向に案内点から離れ始めると、NEXT が切り替わります。[海峡出口の NEXT](docs/strait-next.png) · [同じ付近の全体マップ](docs/strait-traffic.png)

現在の区間から6 kmを超えて離れると「コース外」となり、RETURN は区間上の最寄りの点への方位、REJOIN はそこまでの距離を示します。復帰方向は陸地を迂回しないため、海図を見ながら操船してください。コース外でも航行は続きます。

早送りは航路内で船が前進し、区間の方位との差が10°未満で舵と回頭が落ち着き、次の案内点まで1.3 km以上あるときに使えます。機関操作（W / S・↑ / ↓・Space）や手動操舵は、入力を適用する前に1倍に戻ります。コース離脱や案内点への接近・通過でも1倍に戻ります。再度加速するには倍率キーを押してください。機関・舵・回頭・移動・座礁・通過判定をすべて0.02秒刻みで進めます。

早送りできないときに 2～4 を押すと、TRAVEL の上に「旋回中」「案内点に接近中」などの理由が最長3秒間表示されます。表示が消えても自動では早送りになりません。旋回が収まり、航路内で進行方向が合ってから倍率キーを押し直してください。

![カーグ島沖での北固定海図](docs/kharg-chart.png)

## 航路から見える地形

[カーグ島沖](docs/relief-kharg.png) · [海峡からムサンダム半島を望む](docs/relief-musandam.png)

カーグ島沖からアラビア海まで、陸地の高さに [Copernicus DEM GLO-30](https://dataspace.copernicus.eu/explore-data/data-collections/copernicus-contributing-missions/collections-description/COP-DEM) を使います。建物や植生を含む地表面モデルです。案内航路の 60 km 圏にかかる陸地をゲームの投影に合わせて 30 m 間隔で標本化し、834 タイルを約 12.2 MB の `Resources/Relief.bytes` に収録しました。プレイ時にダウンロードは発生しません。[変換手順・出典と検証方法](tools/relief/README.md)

> produced using Copernicus WorldDEM-30 © DLR e.V. 2010-2014 and © Airbus Defence and Space GmbH 2014-2018 provided under COPERNICUS by the European Union and ESA; all rights reserved.

1 タイルは一辺 5.76 km です。現在地と先読み地点のうち、タイルに近い方からの距離で格子間隔を切り替えます。境界はどの段階も 30 m 間隔です。

| タイルまでの距離 | 基本の格子間隔 |
| --- | --- |
| 5 km 未満 | 30 m |
| 5〜15 km | 60 m |
| 15〜30 km | 120 m |
| 30〜48 km | 240 m |

TRAVEL 中は船速・倍率・船首方位から最大 5.76 km 先まで先読みし、通常の航行では 1 フレームに最大 2 タイルを更新します。出航や大きな位置移動では周辺をまとめて読み込みます。航路を大幅に離れた場合、収録範囲外の陸地は海岸線に沿った簡易平地になります。

## 海岸線と演出の範囲

[カーグ島への接近](docs/kharg-approach.png) · [水際を上空から確認](docs/kharg-beach.png) · [ムサンダムの岩場と遠景](docs/relief-musandam.png)

カーグ島には明るい石灰岩色、ゲシュム島には黄土色、ホルムズ島には赤褐色、ムサンダム半島には灰褐色を配しています。地形の傾斜と標高に合わせ、平坦な低地の砂と斜面の岩肌を混ぜています。海と陸の霞は太陽の向きと時間帯によって変わり、遠くの尾根と海面付近では濃さが変わります。

配色の参考に NASA EOSDIS GIBS の Terra/MODIS 補正反射率・自然色画像（2024-06-10 の[カーグ島](https://gibs.earthdata.nasa.gov/wms/epsg4326/best/wms.cgi?SERVICE=WMS&REQUEST=GetMap&VERSION=1.1.1&LAYERS=MODIS_Terra_CorrectedReflectance_TrueColor&STYLES=&SRS=EPSG:4326&WIDTH=800&HEIGHT=600&FORMAT=image/jpeg&BBOX=49.9,29.0,50.7,29.54&TIME=2024-06-10)と[海峡周辺](https://gibs.earthdata.nasa.gov/wms/epsg4326/best/wms.cgi?SERVICE=WMS&REQUEST=GetMap&VERSION=1.1.1&LAYERS=MODIS_Terra_CorrectedReflectance_TrueColor&STYLES=&SRS=EPSG:4326&WIDTH=800&HEIGHT=600&FORMAT=image/jpeg&BBOX=55.2,25.7,57.2,27.05&TIME=2024-06-10)）を参照しました。色はゲーム用に調整したもので、衛星画像の同梱やプレイ時の外部通信はありません。

`Shoreline.cs` と `Resources/Shoreline.shader` は海図の海岸線から最寄りの岸までの距離を描画用に計算します。岸から最大 900 m の範囲に浅瀬の青緑色を重ね、波打ち際に白波と濡れた砂を描きます。距離画像は一辺 20.48 km、1,024×1,024 画素で、船が中心から約 2 km 離れると更新します。TRAVEL 中も海岸線に追従します。**水色は実際の水深を表しません。**

- 元データは [Natural Earth, 1:10m Physical Vectors – Land](https://www.naturalearthdata.com/downloads/10m-physical-vectors/10m-land/) の [v5.1.2 GeoJSON](https://github.com/nvkelso/natural-earth-vector/blob/v5.1.2/geojson/ne_10m_land.geojson) です。[Public domain](https://www.naturalearthdata.com/about/terms-of-use/) として提供されています。出典・版・変換条件・元ファイルのハッシュは収録データの metadata に残しています。
- 旧プロジェクトの抽出済み `data/regional-coastline.geojson` を内容を変えずに `Assets/Passage/Resources/Coastline.json` として収録しました。東経47.4〜63.6度、北緯21.4〜30.8度の256ポリゴン、4,417座標点です。切り出し後の簡略化許容値は海峡付近0.00035度、その他0.0025度です。
- 投影中心は東経56.32度・北緯26.40度で、出航地点はカーグ島北東沖（東経50.345度・北緯29.304度）です。球面方位正距図法を使い、東をX、北をZ、高さをY、1単位を1 mとして表示します。自船の周囲だけを描画し、船を原点近くに保ちます。接触判定は元のポリゴンと船体を近似した円列を使います。表示用の地形は同じ海岸線で陸海を分け、陸地を最低 1 m としています。細い岬や小島では格子間隔によって見た目と接触位置に差が出ます。
- 岩肌の色や地層、空、波、反射、航跡は演出です。水深・潮流・気象の実測データは使っていません。案内線とゴール線はゲーム用です。実際の航路や海域境界を示すものではありません。
- 船体はコードで造形しています。操船はエンジン応答、船速、舵角、旋回速度の遅れを組み合わせたゲーム用モデルです。実船で検証していません。
- 商船 11 隻はゲーム内の周回航路を走る景観用モデルで、衝突判定はありません。AIS・実船データや外部通信は使いません。全体マップには全船を表示し、3D では 30 km 以内の船を描画します。
- 前進速度に応じて船首の飛沫と白波が変化します。船尾の通過位置を早送り中も記録し、直近の最大 96 点から航跡を描画します。海面は Built-in の反射カメラとシェーダーを使います。

## 港湾・沿岸の街と夜景

[カーグ島沖から見たターミナル](docs/kharg-approach.png) · [貨物港と倉庫街](docs/cargo-harbour.png) · [同じターミナルの夜景](docs/harbour-night.png)

カーグ島のタンク群と積み出し桟橋、ガントリークレーンの並ぶ貨物港 3 か所、沿岸の街 3 か所が見えます。出航時刻を夜に設定すると、街の窓や桟橋の作業灯が点灯します。TRAVEL 中も太陽の高さに合わせて明るさが変わります。

建物や道路はゲーム用に生成した架空の配置です。施設の位置や形状は現地の設備を再現していません。桟橋は景観専用で、接岸操作や衝突判定はありません。座礁判定には従来どおり海図の海岸線を使います。

`Waterfront.cs` と `PortGeometry.cs` で地形の標高に合わせて街区を生成します。建物と灯りをそれぞれ地区ごとに 1 メッシュにまとめ、日中は灯りの描画を止めます。自船から 34 km 以上離れた地区は非表示にし、戻ったときに同じメッシュを再利用します。

## 実装とテスト

`Assets/Passage` 以下の `Pilot.cs` に操船・到達・座礁判定、`Coast.cs` と `JsonParser.cs` に投影と地図読込、`Headlands.cs` に地形、`Geometry.cs` に船体、`Helm.cs` に入力とシーン制御、`Instruments.cs` に計器があります。JSON読込部は旧版の RegionalGeoJsonParser から移植しました。船速や時定数はシーン内の Hormuz Passage → Helm → Handling で調整できます。

出航地点・案内点・初期方位と復帰判定は `Voyage.cs`、北固定の投影と海図描画は `NorthUpMap.cs`、`ChartPanel.cs`、`Resources/Chart.shader` にあります。

Unity Test Runner の PlayMode で `Passage.Tests` を実行できます。仮想キー入力、全区間の自動操船、ゴール、座礁、低速と後進に加え、コース復帰、早送りと1倍の比較、海図描画とキャッシュの連続性を検証します。自動操船はテスト専用です。

Windows での再実行例です。プロジェクトをエディターで閉じ、リポジトリのルートから実行します。

```powershell
$root = (Get-Location).Path
New-Item -ItemType Directory -Force -Path "$root\Verification" | Out-Null
& 'C:\Program Files\Unity\Hub\Editor\6000.5.5f1\Editor\Unity.exe' `
  -batchmode -projectPath "$root\Hormuz.Unity" -runTests -testPlatform PlayMode `
  -testResults "$root\Verification\PlayFinal.xml" -logFile "$root\Verification\PlayFinal.log"
```

描画デバイスがあるバッチ実行では、昼夜や旋回中のカメラ画像も `Verification` に保存します。`RenderCostTests` は旋回中の同一視点を 1440×810 で描画し、10 回のウォームアップ後に 61 回測定します。ログの `PASSAGE camera` は反射と 1 ピクセルの同期読み戻しを含むカメラ描画時間で、操船更新や計器を含めたフレーム全体の時間は測りません。

旧版の整理記録は [Cleanup.tsv](Cleanup.tsv) にあります。旧版のコードや退避フォルダは起動に必要ありません。

## ライセンス

本プロジェクトの独自のコードとドキュメントは [MIT ライセンス](LICENSE) で公開しています。

Copernicus DEM や Natural Earth などの第三者提供データには、各提供元の利用条件が適用されます。出典と権利表記は「[航路から見える地形](#航路から見える地形)」と「[海岸線と演出の範囲](#海岸線と演出の範囲)」をご覧ください。
