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

案内点から1 km以内を通るか、航路中心から左右6 km以内で案内点の通過線を前進方向に越えると、NEXT が進みます。現在の区間から6 kmを超えて離れると「コース外」となり、RETURN は区間上の最寄りの点への方位、REJOIN はそこまでの距離を示します。復帰方向は陸地を迂回しないため、海図を見ながら操船してください。コース外でも航行は続きます。

早送りは航路内で船が前進し、区間の方位との差が10°未満で舵と回頭が落ち着き、次の案内点まで1.3 km以上あるときに使えます。機関操作（W / S・↑ / ↓・Space）や手動操舵は、入力を適用する前に1倍に戻ります。コース離脱や案内点への接近・通過でも1倍に戻ります。再度加速するには倍率キーを押してください。機関・舵・回頭・移動・座礁・通過判定をすべて0.02秒刻みで進めます。

早送りできないときに 2～4 を押すと、TRAVEL の上に「旋回中」「案内点に接近中」などの理由が最長3秒間表示されます。表示が消えても自動では早送りになりません。旋回が収まり、航路内で進行方向が合ってから倍率キーを押し直してください。

![カーグ島沖での北固定海図](docs/kharg-chart.png)

## 海岸線と演出の範囲

- 元データは [Natural Earth, 1:10m Physical Vectors – Land](https://www.naturalearthdata.com/downloads/10m-physical-vectors/10m-land/) の [v5.1.2 GeoJSON](https://github.com/nvkelso/natural-earth-vector/blob/v5.1.2/geojson/ne_10m_land.geojson) です。[Public domain](https://www.naturalearthdata.com/about/terms-of-use/) として提供されています。出典・版・変換条件・元ファイルのハッシュは収録データの metadata に残しています。
- 旧プロジェクトの抽出済み `data/regional-coastline.geojson` を内容を変えずに `Assets/Passage/Resources/Coastline.json` として収録しました。東経47.4〜63.6度、北緯21.4〜30.8度の256ポリゴン、4,417座標点です。切り出し後の簡略化許容値は海峡付近0.00035度、その他0.0025度です。
- 投影中心は東経56.32度・北緯26.40度で、出航地点はカーグ島北東沖（東経50.345度・北緯29.304度）です。球面方位正距図法を使い、東をX、北をZ、高さをY、1単位を1 mとして表示します。自船の周囲だけを描画し、船を原点近くに保ちます。表示地形は150 m格子、接触判定は元のポリゴンと船体を近似した円列を使うため、細い岬や小島では見た目と接触位置に差が出ます。
- 山の高さ、岩肌の色や地層、空、波、反射、航跡は演出です。標高・水深・潮流・気象の実測データは使っていません。案内線とゴール線はゲーム用です。実際の航路や海域境界を示すものではありません。
- 船体はコードで造形しています。操船はエンジン応答、船速、舵角、旋回速度の遅れを組み合わせたゲーム用モデルです。実船で検証していません。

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

描画デバイスがあるバッチ実行では、計器を除いたカメラ画像も `Verification` に保存します。旧版の整理記録は [Cleanup.tsv](Cleanup.tsv) にあります。旧版のコードや退避フォルダは起動に必要ありません。
