# Team3 取引ゲーム ベースシステム

10〜50 人がスマホ・PC のブラウザから参加し、3〜6 個の取引グラフ（銘柄）で数値を売買する仕組みの土台です。
取引の後に行う「最終ゲーム」はまだ未定なので、取引終了時に最終順位を渡すフックだけ用意しています。

## 構成

| 役割 | 端末 | 内容 |
| --- | --- | --- |
| 進行役（サーバー） | PC（エディタ or Windows ビルド） | 価格計算・約定・順位をすべて担当。大画面に全グラフと順位を表示 |
| プレイヤー | スマホ / PC ブラウザ（WebGL） | 参加コードを入力して参加し、売買する |

- 通信: Netcode for GameObjects + Unity Relay（WebSocket / WSS）
- 価格や資産の計算はサーバーだけで行う（クライアントは注文を送るだけなので不正ができない）
- 再接続: 同じブラウザで同じコードに入り直すと資産を引き継ぐ（Unity Authentication の匿名 ID で識別）

## フォルダ

```
Assets/Team3/
  Scripts/Market/   取引ロジック（Unity・ネットワーク非依存の純 C#。テストあり）
    Exchange.cs       取引所。銘柄・プレイヤー資産・注文・順位
    AssetMarket.cs    1 銘柄の価格モデル
    MarketSettings.cs パラメータ
  Scripts/Game/
    Network/          MarketSession（同期の本体）, NetworkConnector（Relay 接続）
    Client/           ClientMarketState（受信した状態。UI はここを読む）
    UI/               コードで組み立てる uGUI 画面
    Config/           MarketConfig（ScriptableObject）
  Editor/             シーン生成メニュー
  Tests/EditMode/     取引ロジックのテスト
```

## 価格の動き方

対数価格 = **トレンド** + **短期のズレ**

- トレンド: ランダムウォーク（`TrendVolatility`）。ニュースで大きくジャンプする（`EventsPerMinute`, `EventSensitivity`）
- 短期のズレ: ノイズ（`NoiseVolatility`）。時間とともに 0 へ戻る（`MeanReversion`）
- プレイヤーの売買: 買うと上がり、売ると下がる。`Liquidity`（金額）ぶんの売買で約 1% 動く。
  そのうち `PermanentImpactRatio` の割合はトレンドとして残り、残りは時間とともに戻る
- 売買にはスプレッド（`SpreadRate`）がかかるので、即座に往復しても得をしない

数値はすべて `Assets/Team3/Config/MarketConfig.asset` のインスペクタで調整できます。銘柄の数（3〜6）もここで変えます。

## はじめに（初回のみ）

1. メニュー **Team3 > Setup Base Scene** を実行 → `Assets/Team3/Scenes/Main.unity` と `MarketConfig.asset` ができる
2. Relay を使う場合: **Edit > Project Settings > Services** で Unity Cloud のプロジェクトにリンクする

## 動作確認

- **Relay なし（開発用）**: 1 つ目で `LOCAL HOST`、2 つ目以降で名前を入れて `LOCAL JOIN`（アドレスは 127.0.0.1 か進行役 PC の LAN IP）
- **Relay あり**: 進行役が `HOST GAME (Relay)` → 表示された参加コードをプレイヤーが入力して `JOIN`
- 複数の端末を手元で試すには、Windows ビルドを複数起動するか Multiplayer Play Mode パッケージを使う
- 進行役画面で時間を選んで `START`。時間切れか `END` で終了し、全員に最終順位が表示される。`NEW ROUND` でやり直し

## 本番の配り方（どこからでも参加できる形）

- プレイヤー用（WebGL）: **Team3 > Build > Publish WebGL to GitHub Pages** で https://tanaasobi.github.io/EL6-3/ に公開
  - 初回のみ GitHub の Settings > Pages で「Deploy from a branch」→ `gh-pages` / `(root)` を選んで Save
  - gh-pages ブランチは毎回 1 コミットに作り直して強制 push する（履歴が増えないように）
- 進行役用（Windows）: **Team3 > Build > Host (Windows)** → `Builds/Host/EL6th_Team3_Host.exe`
- 進行役が `HOST GAME (Relay)` を押すと、画面に `https://tanaasobi.github.io/EL6-3/?code=参加コード` が出る。
  プレイヤーはこの URL を開けばコードが入力済みになる
- `MarketConfig` の `PlayerWebUrl` を空にすると、代わりに進行役 PC から同じ Wi-Fi 向けに配信する（http://PCのIP:8000/）

## 最終ゲームへのつなぎ込み

取引終了時にサーバーで `MarketSession.ServerTradingFinished` が呼ばれ、資産額順の最終順位（`PlayerStanding` のリスト）が渡されます。
最終ゲームはここから始めてください。

## 既知の制約・TODO

- UI は英語表記。内蔵フォントは WebGL で日本語を表示できないため、日本語にするにはフォント（例: Noto Sans JP）をプロジェクトに入れる必要がある（プレイヤー名も同様）
- 進行役画面の URL は文字表示のみ（QR コード表示は未対応）
- 空売り・信用取引はなし（持っている分だけ売れる）
