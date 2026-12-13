# Hormuz Passage

民間タンカーでホルムズ海峡からオマーン湾を抜け、アラビア海側のゴール線を越える、1人用の3D航海ゲームです。船は全長300 m、幅50 mを基準にしています。実際の航海や訓練には使えません。

## 出航

Unity Hub で `Hormuz.Unity` をプロジェクトとして追加し、Unity **6000.5.5f1** で開きます。`Assets/Passage/Hormuz3D.unity` を開いて Play を押し、Game ビューをクリックしてください。編集時はシーンに `Hormuz Passage` があり、Play 時に船・景観・カメラ・計器が生成されます。Build Settings に登録したシーンはこの1つです。描画には Built-in Render Pipeline を使います。

1. **Wを約2秒押す**と機関指令がほぼ最大になります。指令を離しても設定は維持され、船はゆっくり加速します。最初は東向きです。
2. 右上は北が上の地図です。自船は金色、水色はゲーム用の案内線です。左下の HEADING を右上の NEXT の方位に近づけます。北が0°、東が90°です。舵を戻してからもしばらく回頭します。
3. 岬を回ったら外洋に向かいます。左上はゴール線までの直線距離です。金色のゴール線を外洋方向へ横切ると **Passage complete**、陸と接触すると **Aground** で終了します。

| 操作 | 効果 |
| --- | --- |
| W / S または ↑ / ↓ | 機関指令を増減。負の指令で制動してから後進 |
| Space | 機関を中立にして惰性航行 |
| A / D または ← / → | 左舵・右舵。離すと徐々に中央へ |
| 1 / 2 / 3 / 4 | 航行距離の倍率を 1 / 30 / 120 / 300 倍に変更。初期値は30倍 |
| 右ドラッグ / ホイール | 視点を回転 / ズーム |
| C / R | 船尾側にカメラを戻す / 出航状態に戻す |

海岸付近では1倍か30倍を推奨します。倍率は移動距離にだけかかり、加速や操舵の応答時間は変わりません。高倍率では同じ舵角でも回り切るまでに長い距離を進みます。計器の速度は倍率をかける前のノット値です。

## 海岸線と演出の範囲

- 元データは [Natural Earth, 1:10m Physical Vectors – Land](https://www.naturalearthdata.com/downloads/10m-physical-vectors/10m-land/) の [v5.1.2 GeoJSON](https://github.com/nvkelso/natural-earth-vector/blob/v5.1.2/geojson/ne_10m_land.geojson) です。[Public domain](https://www.naturalearthdata.com/about/terms-of-use/) として提供されています。出典・版・変換条件・元ファイルのハッシュは収録データの metadata に残しています。
- 旧プロジェクトの抽出済み `data/regional-coastline.geojson` を内容を変えずに `Assets/Passage/Resources/Coastline.json` として収録しました。東経47.4〜63.6度、北緯21.4〜30.8度の256ポリゴン、4,417座標点です。切り出し後の簡略化許容値は海峡付近0.00035度、その他0.0025度です。
- 出発点の東経56.32度・北緯26.40度を中心に球面方位正距図法を使い、東をX、北をZ、高さをY、1単位を1 mとして表示します。自船の周囲だけを描画し、船を原点近くに保ちます。表示地形は150 m格子、接触判定は元のポリゴンと船体を近似した円列を使うため、細い岬や小島では見た目と接触位置に差が出ます。
- 山の高さ、岩肌の色や地層、空、波、反射、航跡は演出です。標高・水深・潮流・気象の実測データは使っていません。案内線とゴール線はゲーム用です。実際の航路や海域境界を示すものではありません。
- 船体はコードで造形しています。操船はエンジン応答、船速、舵角、旋回速度の遅れを組み合わせたゲーム用モデルです。実船で検証していません。

## 実装とテスト

`Assets/Passage` 以下の `Pilot.cs` に操船・到達・座礁判定、`Coast.cs` と `JsonParser.cs` に投影と地図読込、`Headlands.cs` に地形、`Geometry.cs` に船体、`Helm.cs` に入力とシーン制御、`Instruments.cs` に計器があります。JSON読込部は旧版の RegionalGeoJsonParser から移植しました。船速や時定数はシーン内の Hormuz Passage → Helm → Handling で調整できます。

Unity Test Runner の PlayMode で `Passage.Tests` を実行できます。実シーンへの仮想キー入力、案内点に沿った自動操船、逆方向と線の延長上でのゴール無効化、座礁、舵の遅れ、低速と後進を対象にしています。自動操船はテスト専用です。

Windows での再実行例です。プロジェクトをエディターで閉じ、リポジトリのルートから実行します。

```powershell
$root = (Get-Location).Path
New-Item -ItemType Directory -Force -Path "$root\Verification" | Out-Null
& 'C:\Program Files\Unity\Hub\Editor\6000.5.5f1\Editor\Unity.exe' `
  -batchmode -projectPath "$root\Hormuz.Unity" -runTests -testPlatform PlayMode `
  -testResults "$root\Verification\PlayFinal.xml" -logFile "$root\Verification\PlayFinal.log"
```

描画デバイスがあるバッチ実行では、計器を除いたカメラ画像も `Verification` に保存します。旧版の整理記録は [Cleanup.tsv](Cleanup.tsv) にあります。旧版のコードや退避フォルダは起動に必要ありません。
