# CSL G-Map Like Exporter

A **Cities: Skylines** mod that exports your city's roads, railways, transit lines, terrain, and landmarks into a standalone, interactive Google Maps-style HTML file.

* **Latest Version:** v1.1.0.0
* **Steam Workshop:** [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3848643585)
* **Blog / Guide:** [asobu.blog (English Guide)](https://asobu.blog/blog/csl-g-map-like-exporter-en/)
* **Sample MAP:** [SAMPLE MAP](https://asobu.blog/cgme_sample_map.html)
* **Author:** Mizunyan (Steam Workshop Name：rockpara73)

---

## Features

* **Google Maps-Style Interactive HTML Output:** Generates a single self-contained `.html` file that runs smoothly in any modern web browser without external dependencies.
* **81-Tile Terrain & Water:** Renders full 81-tile elevation contours and coastlines/rivers.
* **Road Network & Custom Road Names:** Displays highways, avenues, local streets, and tunnels. Custom/renamed road names in-game are rendered curved along the road geometry.
* **Railways & Transit Lines:** Visualizes Train, Metro, Monorail, and Tram lines with color-coded routes, stop markers, and click-to-highlight support.
* **Landmarks, Stations, Districts & Traffic Lights:** Automatically extracts train/metro stations, renamed buildings (landmarks), district names, and signalized intersections.
* **Search & Layer Toggles:** Search for stations, landmarks, or districts, and toggle individual map layers on/off.
* **Timestamped PNG Image Export:** Save either the current viewport or the entire 81-tile map as high-resolution `.png` images with automatic timestamps.
* **Bilingual Web UI:** Switch between English and Japanese (`EN / 日本語`) directly inside the exported map viewer.
* **Zero External Mod Dependencies:** Built purely with standard Cities: Skylines / Unity APIs (no Harmony required). Works on Windows and Mac.

## How to Use

1. Enable **CSL G-Map Like Exporter** in the Content Manager.
2. Load your city in-game.
3. Press **`F10`** (or **`Ctrl + Shift + G`** on Mac / if `F10` is mapped to a system shortcut), or click the export button in **Options > CSL G-Map Like Exporter**.
4. The HTML map is saved to the `GMapLikeExport` folder inside your Cities: Skylines local app data directory and opens automatically in your default browser.

## Building from Source

1. Open `CslGmapLikeExporter.csproj` in Visual Studio.
2. Add references to the following DLLs from your Cities: Skylines installation folder (`Cities_Data/Managed/`):
   * `Assembly-CSharp.dll`
   * `ColossalManaged.dll`
   * `ICities.dll`
   * `UnityEngine.dll`
3. Build the solution (`Release` / `Any CPU`) to generate `CslGmapLikeExporter.dll`.

## License

This project is licensed under the MIT License. See the `LICENSE` file for details.

---

# CSL G-Map Like Exporter（日本語）

**Cities: Skylines** の都市データ（道路・線路・路線図・地形・施設名など）を、ブラウザで拡大・縮小・検索できる **Googleマップ風のインタラクティブHTMLファイル** として出力するMODです。

* **最新バージョン:** v1.1.0.0
* **Steamワークショップ:** [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3848643585)
* **解説ブログ:** [あそぶログ！](https://asobu.blog/blog/csl-g-map-like-exporter/)
* **サンプル地図:** [SAMPLE MAP](https://asobu.blog/cgme_sample_map.html)
* **制作:** みずにゃん (Steamワークショップ名：rockpara73)

## 主な機能

* **単体HTMLファイル出力:** 外部通信不要のスタンドアロンHTMLを出力し、ブラウザ上で軽快にスクロール・ズーム操作ができます。
* **81タイル全域の地形・水域再現:** 山の等高線（緑地）と海・河川の輪郭を81タイル全域で描画します。
* **道路ネットワーク＆カスタム道路名表示:** 高速道路・幹線道路・一般道・トンネルを描画。ゲーム内で名称変更した道路名は、道路のカーブに沿って表示されます。
* **鉄道・公共交通路線図:** 鉄道・地下鉄・モノレール・トラムの路線をラインカラー付きで描画し、クリックで特定路線の強調表示が可能です。
* **駅・施設・地区・信号交差点の表示:** 鉄道/地下鉄駅、名称変更した建物（ランドマーク）、地区名、信号機付き交差点を自動抽出します。
* **検索＆レイヤー表示切替:** 駅名・施設名・地区名の検索ジャンプや、各種レイヤーのON/OFF切り替えに対応しています。
* **タイムスタンプ付きPNG画像保存:** 「表示中の画面」または「81タイル全体図」をタイムスタンプ付きのPNG画像として保存できます。
* **日英UI切替:** 出力されたHTMLマップ画面の右上ボタンから、日本語と英語の表示をいつでも切り替えられます。
* **前提MOD不要:** Harmonyなどの外部ライブラリを使わず標準APIのみで動作するため軽量で、Windows / Mac 両環境に対応しています。

## 使い方

1. ゲーム内のコンテンツマネージャーで **CSL G-Map Like Exporter** を有効にします。
2. セーブデータを読み込みます。
3. ゲーム画面で **`F10` キー**（MacやF10が使えない環境では **`Ctrl + Shift + G`**）を押すか、**オプション ＞ G-Map風HTML出力設定** のボタンを押します。
4. Cities: Skylines のローカルデータフォルダ内の `GMapLikeExport` フォルダにHTMLが出力され、既定のブラウザで自動的に開きます。

## ビルド方法

1. Visual Studio で `CslGmapLikeExporter.csproj` を開きます。
2. Cities: Skylines インストール先（`Cities_Data/Managed/`）にある以下のDLLを参照に追加します。
   * `Assembly-CSharp.dll`
   * `ColossalManaged.dll`
   * `ICities.dll`
   * `UnityEngine.dll`
3. ビルドを実行すると `CslGmapLikeExporter.dll` が生成されます。

## ライセンス

MIT License のもとで公開しています。詳細は `LICENSE` ファイルをご確認ください。
