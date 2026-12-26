# RoadGenerator

道路を生成するC#のツール。まずUnityで使い、将来はUnity以外のプロジェクトでも使えるようにする。目的は、都会から田舎まで、日本の道路を再現すること。

## 共通ルール

- 会話中の返答はすべて日本語で行う。
- コミットメッセージは日本語で書く（ユーザーの指定）。
- PR、PRへのコメント、コードレビューは日本語で書く。
- PR・コメント・レビューなど、日本語で書く公開文章には `natural-japanese:natural-japanese` と `yomiyasu:yomiyasu` のスキルを使って文章を整える。普段の会話では使わない。
- Unityの作業（スクリプト・シーン・アセット・パッケージ・エディタの操作など）をするときは、`unity:using-unity` のスキルを使う。
- 少しでも不明瞭な点があれば、推測で進めずにユーザーに質問する。
- 作業は基本的にブランチを切って行う。ブランチ名は `feature/xxx`（機能追加）、`fix/xxx`（修正）、`docs/xxx`（ドキュメント）、`refactor/xxx`（リファクタリング）のいずれかの形にする。プロジェクトに固有の命名規則があれば、そちらに従う。
- ライセンスが関わる場面（公開、配布、外部のコードや素材の取り込みなど）では、勝手に決めずユーザーに確認する。
- このCLAUDE.mdは極力100行以内、大きくなっても200行以内に収める。更新するときは行数を確認し、超えそうなら詳細を `docs/claude/` の資料に移す。コードを読めば分かることは書かず、間違えると手戻りになることだけを書く。
- CLAUDE.md と `docs/claude/`（Claudeのメモ用資料）は git で管理する（`.gitignore` には入れない）。

## スキル（superpowers・karpathy-guidelines・grilling）

- superpowers は起動時に自動で読み込まれる。スキルの手順とこのファイルが食い違うときは、このファイルを優先する。
- コードを書く・直す・レビューするときは `andrej-karpathy-skills:karpathy-guidelines` に従う。
- 設計前の質問は superpowers の brainstorming で行う。`mattpocock-skills:grilling` は、ユーザーが grill（/grill-me など）を頼んだときだけ使う。
- 質問で決まったことと理由は、/clear で消えないように `docs/claude/progress.md` に書く。
- 設計書・計画書は日本語で、`docs/claude/specs/`・`docs/claude/plans/` に置く（既定の `docs/superpowers/` は使わない）。計画書に書くコミットメッセージも日本語にする。
- TDD: Coreのテストは、Claudeが `dotnet test` で失敗と成功を確かめる。Unity側のテスト（EditMode）も、「実行・確認」のコマンドで確かめる。
- git worktree は使わず、このフォルダでブランチを切る。Unityエディタはこのフォルダの中のプロジェクトを開くので、worktree ではエディタでの再生で確かめられないため。
- ブランチの仕上げでは、新機能や挙動が変わる変更は PR を作り、マージはユーザーが行う。誤字やドキュメントの軽い修正、GitHub のリモートがない場合は、差分を見せて了解を得てからローカルでマージする。進捗の更新は、マージ前の同じブランチに含める。

## 実行・確認

- 開発に使うUnityは 6000.3.16f1。
- Coreのビルドとテストは、ルートで `dotnet test` を実行する。
- Unity側のテストは、`UnityProject` をエディタで開いていないときに、次のコマンドで実行する（Git Bash、1〜3分）。開いているときは、閉じてもらうかTest Runnerでの実行を頼む。結果は `UnityProject/Logs/` のXMLで確かめる。

  ```bash
  "/c/Program Files/Unity/Hub/Editor/6000.3.16f1/Editor/Unity.exe" -batchmode -projectPath "$(pwd -W)/UnityProject" -runTests -testPlatform EditMode -testResults "$(pwd -W)/UnityProject/Logs/test-results.xml" -logFile "$(pwd -W)/UnityProject/Logs/test.log"
  ```

- `.meta` の過不足は `bash tools/check-meta.sh` で調べる。GitHubのCIは、PRと `main` の更新で `dotnet test` とこのスクリプトを動かす。Unityのテストは、ライセンス情報の登録が必要なのでCIでは動かさない。
- Unity Hubでは `UnityProject` を開く。リポジトリのルートを開くと、ルートに `Assets` や `Library` が作られてしまう。
- 見た目は、まずClaudeが見本のシーンの写真（`UnityProject/Logs/photos/`）を撮って確かめる。上のコマンドの `-runTests` から `-testResults …` までを、次に替える。見本のシーンや付属のアセットを作り直すときは、同じ形で `SampleSceneBuilder.Build`、`StandardAssetBuilder.Build` を呼ぶ。

  ```text
  -quit -executeMethod RoadGenerator.DevTools.ScenePhotographer.TakeAll
  ```

- エディタの画面での操作と引き心地は、Claudeには確かめられない。最後の確認はユーザーに依頼し、コードだけで判断したことは「未確認」と明記する。

## 構成

詳細と理由は `docs/claude/specs/2026-12-23-project-structure-design.md`。

- `Packages/com.eyunya11.roadgenerator/`: 配布するUnity用パッケージ。Coreのソースは、この中の `Runtime/Core/` だけに置く。`Runtime/Unity/`（`UnityRuntime`）は表示と保存、`Editor/`（`UnityEditorTools`）はエディタのメニューと設定画面。
- `src/RoadGenerator.Core/`: 上のCoreのソースをコンパイルする.NET用のcsproj。ソースは置かない。
- `tests/RoadGenerator.Core.Tests/`: Coreのテスト。
- `UnityProject/`: 動作確認用のUnityプロジェクト。`Assets/Tools/Editor/` は、付属のアセット、見本のシーン、写真を作る道具で、配布しない。

## 命名規則・方針

命名規則:

- 型・メソッド・プロパティは PascalCase、引数・ローカル変数は camelCase、インターフェースは先頭に `I` を付ける。
- privateフィールドは `_camelCase`。`[SerializeField]` を付けたものも同じ。
- 1ファイル1型とし、ファイル名は型名と同じにする。
- 名前空間は `RoadGenerator.Core`（計算部分）、`RoadGenerator.UnityRuntime`（Unityとの接続）、`RoadGenerator.UnityEditorTools`（エディタ用）に分ける。`RoadGenerator.Unity` と `RoadGenerator.Editor` は、`Unity.Mathematics` や `Editor` クラスと衝突してコンパイルエラーになるので使わない。

方針:

- Core は `UnityEngine` や `UnityEditor` に依存させない。Unity以外でも使うため、Unity側は Core の結果を変換するだけにする。
- 生成処理はランタイムでも動く形にし、エディタ用の画面はその上に載せる。
- 入力は、手で引いた線、自動生成、実在の地図データの3種類。どれも同じ道路データに変換してから形状を作る。
- 自動生成は、同じシード値と設定なら同じ結果になるようにする。
- 道路の幅や線などの標準値は、日本の基準に合わせる。調べた値と出典は `docs/claude/road_standards.md`。
- 道路を引く操作は Cities: Skylines II を手本にし、足りない点を補う。調べたことは `docs/claude/road_tool_reference.md`。

## 注意点

- ライセンス: MIT。公開する予定なので、取り込むコードや素材がMITでの配布と両立するかを確かめる。
- `UnityProject` にあるUnityのテンプレートのファイルはUnity Companion Licenseで、MITの対象外（`UnityProject/NOTICE.md`）。
- 実在の地図データには、提供元ごとのライセンスがある（例: OpenStreetMap は ODbL）。取り込む前に、条件をユーザーに確認する。
- Core は .NET Standard 2.1 と C# 9.0 で書き、NuGetパッケージに依存させない。Unity側でも同じソースをコンパイルするため。
- `Packages/` にファイルを追加したら、Unityで一度開いてもらい、生成された `.meta` も一緒にコミットする。`.meta` がないファイルは、Git URLで導入した側のUnityで無視される。

## 作業進捗

会話の最初に `docs/claude/progress.md` を読み、前回の続きから始める。ユーザーはタスクを終えると `/clear` で会話を消すので、会話の記憶には頼らない。

作業の区切り（PRの作成、コードレビュー、マージの直前など）ごとに、次の2か所を更新する。

- この節: 現在の状況と次の候補だけを数行で簡単に書く。
- `progress.md`: 次の会話が読むだけで再開できるように、作業中のブランチとPR、次の最初の一手、決めたことと理由、未解決の点、ハマりやすい点を書く。経緯や会話のログは書かない。

- 現在: 手で引いた線から道路を作る機能は、すべて `main` にマージ済み（PR #8まで）。今の段階「交差点」は7つのPRに分ける。1つ目「でき方と形」と2つ目「線、横断歩道、止まれ」はマージ済み（PR #9、#10）。3つ目「信号」はPRを作り、ユーザーの確認とマージを待っている（PR #11、ブランチ `feature/junction-signals`）。
- 次の候補: マージされたら、4つ目のPR（設計書 `docs/claude/specs/2026-12-25-intersections-design.md` の「作る順番」）の計画書を書く。
- 詳細: `docs/claude/progress.md`
