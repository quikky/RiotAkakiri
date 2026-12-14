<div align="center">
  <img src="assets/app_icon.png" alt="Riot Akakiri Icon" width="144" height="144" />

  <h1>Riot Akakiri</h1>

  <p>
    <strong>Riot Client のアカウントをワンクリックで安全・高速に切り替える Windows デスクトップツール</strong>
  </p>

  <p>
    <a href="https://github.com/quikky/RiotAkakiri/releases/latest">
      <img src="https://img.shields.io/github/v/release/quikky/RiotAkakiri?style=flat-square&color=e11d48&label=Latest%20Release" alt="Latest Release" />
    </a>
    <a href="https://github.com/quikky/RiotAkakiri/releases">
      <img src="https://img.shields.io/github/downloads/quikky/RiotAkakiri/total?style=flat-square&color=3b82f6&label=Downloads" alt="Downloads" />
    </a>
    <a href="https://github.com/quikky/RiotAkakiri/actions/workflows/release.yml">
      <img src="https://img.shields.io/github/actions/workflow/status/quikky/RiotAkakiri/release.yml?style=flat-square&label=Build" alt="Build Status" />
    </a>
    <img src="https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011-0f172a?style=flat-square&logo=windows" alt="Windows 10/11" />
  </p>

  <p>
    <a href="#-ダウンロード">ダウンロード</a> •
    <a href="#-主な機能">主な機能</a> •
    <a href="#-使い方初めての方へ">使い方</a> •
    <a href="#-よくある質問-faq">FAQ</a> •
    <a href="#-ビルド・自動リリース">開発・ビルド</a>
  </p>
</div>

<br />

<div align="center">
  <img src="docs/main.png" alt="Riot Akakiri メイン画面" width="420" />
</div>

---

## ✨ 主な機能

- **🔐 セッション切り替え方式（ID/PW 再入力不要）**
  Riot Client のログインセッションを Windows DPAPI（端末固有暗号化）でローカル保存し、アカウント選択だけで即座に切り替えます。パスワードを平文保存したり、キーボード自動入力に頼ったりしません。
- **🎮 インストール済みゲームの自動検出＆直接起動**
  PC にインストールされている Riot タイトル（League of Legends / TFT / VALORANT / LoR / 2XKO）を自動判別し、上部のゲームバーに表示します。選んだゲームをそのまま直接起動できます（`--allow-direct-launch` 対応・設定で表示カスタマイズ可能）。
- **🏆 全アカウントのランク情報を一括取得**
  ヘッダーの更新ボタン（`↻`）から、登録済みアカウントの **LoL / TFT** ランクを API キー不要で一括取得し、各カードに表示・保存します（任意で HenrikDev API キーを設定すれば VALORANT にも対応）。
- **🪶 省メモリ・タスクトレイ常駐**
  単体 EXE（約 150 KB・追加ランタイム不要）。「×」でタスクトレイに格納すると自動でワーキングセットを解放し、常駐時のメモリ消費を数 MB に抑えます。
- **🛡️ 誤切り替え防止＆快適設計**
  - 試合中・マッチング中の切り替え前に警告ダイアログを表示
  - OS の言語設定に合わせて Riot Client を起動（日本語環境なら自動で `ja_JP`）
  - デスクトップへの不要なショートカット再生成を抑制
  - 終了済み Riot Client のタスクトレイ残骸アイコンを自動掃除
  - ウィンドウ端ドラッグでサイズ自由変更＆メイン画面内で完結するインライン設定

---

## 📥 ダウンロード

インストール不要の単体実行ファイル（`RiotAkakiri.exe`）です。

1. [**Releases ページ**](https://github.com/quikky/RiotAkakiri/releases/latest) を開く
2. Assets から **`RiotAkakiri.exe`** をダウンロード
3. 好きなフォルダに置いてダブルクリックで起動

> **動作環境**: Windows 10 / Windows 11（.NET Framework 4.x 標準搭載環境）

---

## 🚀 使い方（初めての方へ）

### 1. アカウントを登録する
右上の **`＋`** ボタンからアカウントを追加します。方法は 2 つあります。

- **現在ログイン中のアカウントを取り込む（一番かんたん）**
  すでに Riot Client にログインしている状態で「現在ログイン中のアカウントを取り込む」を押すだけで登録完了です。
- **新しくログインして追加する**
  Riot Client が開くので、**「ログイン状態を維持する（Stay signed in）」に必ずチェックを入れて** ログインしてください。完了すると自動でセッションが保存されます。

<p align="center">
  <img src="docs/stay_signed_in.gif" alt="Stay signed in" width="480" />
</p>

### 2. 起動したいゲームを選ぶ（任意）
上部のゲームアイコンバーから、切り替え後にそのまま起動したいゲームを選べます。
- Riot Client アイコンを選ぶと、クライアントのみ起動します。
- 各ゲームアイコンを選ぶと、切り替え後にそのゲームを直接起動します。

### 3. アカウントをクリックして切り替え
一覧からアカウントをクリックするだけで、現在のセッションを自動バックアップしたうえで対象アカウントへ切り替わります。

---

## 🔒 セキュリティとプライバシー

- **ローカル完結**: セッション情報やアカウント一覧はすべてお使いの PC 内（`%APPDATA%\RiotKirikae\`）にのみ保存されます。
- **Windows DPAPI 暗号化**: 保存されたセッションは現在の Windows ユーザー・PC 固有の鍵で暗号化されており、他の PC へコピーしても復号できません。
- **通信先**: ランク取得ボタンを押したときのみ、公開プロファイル情報取得のため OP.GG / MetaTFT（および任意設定時のみ HenrikDev）へ Riot ID を送信します。

---

## ❓ よくある質問 (FAQ)

<details>
<summary><strong>起動時に「Windows によって PC が保護されました（SmartScreen）」と出ます</strong></summary>
<br />
個人開発の署名なし EXE のため初回のみ表示されることがあります。「詳細情報」→「実行」で起動できます。気になる場合はソースコードを確認のうえ、ご自身の PC で <code>build.bat</code> からビルドしてご利用ください。
</details>

<details>
<summary><strong>切り替えてもログイン画面が出てしまいます</strong></summary>
<br />
Riot Client でログインした際に <strong>「ログイン状態を維持する」</strong> のチェックが外れていると、再利用可能なセッションが生成されません。チェックを入れてログインし直した後、カードの <code>...</code> メニューから「現在のセッションを上書き保存」を実行してください。
</details>

<details>
<summary><strong>VALORANT のランクも取得したい</strong></summary>
<br />
Riot の仕様上、VALORANT のランク取得には API キーが必要です。ヘッダーの歯車アイコン（⚙）から設定画面を開き、HenrikDev API キーを入力して保存すると、ランク一括取得時に VALORANT も自動で取得されるようになります。
</details>

<details>
<summary><strong>データやログはどこに保存されますか？</strong></summary>
<br />
設定画面下部の「データフォルダを開く」「ログフォルダを開く」ボタンからすぐ開けます（実体は <code>%APPDATA%\RiotKirikae\</code> です）。
</details>

---

## 🛠️ ビルド・自動リリース

### ローカルでのビルド
Visual Studio は不要です。Windows 標準の .NET Framework コンパイラ（`csc.exe`）だけでビルドできます。

```bat
build.bat
```

成功すると `dist\RiotAkakiri.exe` が生成されます。

### GitHub Actions による自動 Release
`.github/workflows/release.yml` により、`v*` タグを push するだけで Windows ランナー上で自動ビルドされ、GitHub Releases に `RiotAkakiri.exe` と `SHA256SUMS.txt` が自動添付されます。

```bash
git tag v1.0.1
git push origin v1.0.1
```

GitHub の **Actions → Build & Release Riot Akakiri → Run workflow** から手動実行することもできます。
