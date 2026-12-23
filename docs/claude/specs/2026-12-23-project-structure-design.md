# フォルダ構成とCoreの参照方法 設計書

- 日付: 2026-12-23
- 状態: 承認済み（2026-12-23）。「CI」はあとから足し、計画書の実行の指示とあわせて承認

## 目的

道路の計算部分（Core）を、UnityからもUnity以外のC#プロジェクトからも使えるようにする。
この設計で決めるのは、フォルダ構成、Coreの参照方法、GitHubでのCIとする。

## やらないこと

- 道路データの形や生成処理の設計。別の設計書で扱う。
- C#以外の言語から使うための仕組み。必要になったら、道路データをファイルに書き出す方法を検討する。
- NuGetやUnityのレジストリでの公開。
- CIでのUnityのテスト。理由は「CI」に書く。

## 比べた案

| 案 | 仕組み | 選ばなかった理由 |
|---|---|---|
| **A. ソースを共有（採用）** | Coreのソースを1か所に置き、Unityと.NETのプロジェクトの両方でコンパイルする | － |
| B. DLLを渡す | CoreをビルドしたDLLを、Unity用パッケージに入れる | 直すたびにビルドとコピーが必要で、DLLもgitに入る |
| C. パッケージを2つに分ける | Core用とUnity用のパッケージを別々に作る | Git URLで入れるパッケージは、別のGitパッケージへの依存を宣言できない。使う人が両方を登録することになる |

案Aでは、Coreの置き場所がUnity用パッケージの中になる。1つの変更が両方に反映され、導入もURL 1つで済むので、これは受け入れる。

## フォルダ構成

```text
RoadGenerator/
├─ Packages/com.eyunya11.roadgenerator/   配布するUnity用パッケージ
│  ├─ package.json
│  ├─ LICENSE.md
│  ├─ Runtime/Core/      RoadGenerator.Core
│  ├─ Runtime/Unity/     RoadGenerator.UnityRuntime
│  ├─ Editor/            RoadGenerator.UnityEditorTools
│  └─ Tests/Editor/      Unityが必要なテスト
├─ src/RoadGenerator.Core/          Coreの.NET用csproj（ソースは置かない）
├─ tests/RoadGenerator.Core.Tests/  Coreのテスト（dotnet testで動かす）
├─ UnityProject/                    動作確認用のUnityプロジェクト
├─ tools/check-meta.sh               .metaの過不足を調べるスクリプト
├─ .github/workflows/ci.yml          GitHub ActionsのCI
├─ docs/claude/
├─ RoadGenerator.slnx
└─ .gitignore
```

参照の向きは次のとおり。逆向きの参照は作らない。

```text
RoadGenerator.UnityEditorTools → RoadGenerator.UnityRuntime → RoadGenerator.Core
RoadGenerator.UnityEditorTools → RoadGenerator.Core
```

## 決まり

### Core

- 対象は .NET Standard 2.1、言語は C# 9.0。Unity 6000.3 の既定と同じにする。
- asmdefの「No Engine References」を有効にし、`UnityEngine` と `UnityEditor` を参照できなくする。
- .NET用のcsprojは、`Packages/com.eyunya11.roadgenerator/Runtime/Core/` のソースを直接コンパイルする。csprojをパッケージの外に置くのは、`bin` と `obj` をUnityに読み込ませないため。
- NuGetパッケージに依存させない。csprojに追加しても、Unity側には入らないため。

### Unity用パッケージ

- パッケージ名は `com.eyunya11.roadgenerator`、最初のバージョンは `0.1.0`、対応するUnityは `6000.3` 以降とする。
- `UnityProject/Packages/manifest.json` から `file:../../Packages/com.eyunya11.roadgenerator` で参照する。パッケージのテストを動かすため、`testables` にもパッケージ名を書く。
- ファイルを追加したら一度Unityで開き、生成された `.meta` も一緒にコミットする。`.meta` がないファイルは、Git URLで導入した側のUnityで無視される。
- ルートの `LICENSE` と同じ内容を `LICENSE.md` として入れ、パッケージだけが配られても著作権表示が残るようにする。

### gitで管理しないもの

- `UnityProject/` の `Library`、`Temp`、`Logs`、`UserSettings` などの生成物
- `UnityProject/` にUnityが生成するcsprojとソリューション。`src/` と `tests/` のcsprojは管理する。
- `src/` と `tests/` の `bin`、`obj`

## CI

GitHub Actionsで、PRを作ったとき、PRに追加でプッシュしたとき、`main` が更新されたときに動かす。確認は次の2つで、片方が失敗してももう片方の結果が分かるように、別々のジョブにする。

| ジョブ | 確認すること |
|---|---|
| `core` | `dotnet test` が成功する。Coreに `UnityEngine` やC# 10以降の書き方が入ると失敗する |
| `package` | `tools/check-meta.sh` が成功する。`.meta` の付け忘れと、元のファイルが消えて残った `.meta` を見つける |

Unityのテストは、CIでは動かさない。動かすには、Unityのライセンスファイル、メールアドレス、パスワードをGitHubのSecretsに登録する必要があるため。当面は、Claudeが手元のコマンドで動かして確認する。Unity側のコードが増えて手作業が負担になったら、改めて検討する。

CIを動かすには、GitHubのリポジトリが要る。リポジトリの作成とプッシュは、公開範囲をユーザーに確認してから行う。

## 最初に作る範囲

1. ルートの `.gitignore` とソリューション、Coreのcsproj、テスト用プロジェクトを作る。
2. パッケージの `package.json`、`LICENSE.md`、Coreのasmdefを作る。
3. Coreに接続確認用の仮の型を1つ置き、.NETとUnityの両方のテストから呼ぶ。仮の型は、最初の機能を作るときに消す。
4. `UnityProject/` を作り、パッケージを参照させる。
5. `tools/check-meta.sh` とCIを作り、GitHubで動くことを確かめる。

`Runtime/Unity/` と `Editor/` は、最初のコードを書くときに作る。スクリプトのないasmdefは、Unityが警告を出すため。

### 分担

- Claude: ファイルの作成、`dotnet test` とUnityのテスト（EditMode）での確認。`UnityProject` も、エディタ付属のURPテンプレートから作る。
- ユーザー: Unityエディタで `UnityProject` を開いたときの表示の確認。

## 完了の条件

- `dotnet test` が成功する。
- Coreに `UnityEngine` を使うコードを一時的に入れると、`dotnet build` が失敗する。
- Unityでプロジェクトを開いたとき、Consoleにエラーが出ない。
- UnityのTest Runnerで、EditModeのテストが成功する。
- パッケージ内の全ファイルの `.meta` がコミットされている。
- GitHubのPRで、CIの2つのジョブが成功する。

Git URLでの導入は、GitHubにリポジトリを作ったあとで確認する。

## Claudeが決めた細部

確認のときに、変えたいものがあれば指定してもらう。

- テストのライブラリは NUnit にする。Unity Test Framework もNUnitを使うので、書き方がそろう。
- .NET側のテストは `net10.0` で動かす。このPCに .NET 10 のSDKが入っている。
- 動作確認用のプロジェクトは URP（Universal 3D）にする。パッケージ自体はURPに依存させない。

## 参考資料

- [GameCIでのUnityライセンスの登録](https://game.ci/docs/github/activation)
- [C#のバージョン](https://docs.unity3d.com/6000.3/Documentation/Manual/csharp-compiler.html)
- [.NETの互換性レベル](https://docs.unity3d.com/6000.3/Documentation/Manual/dotnet-profile-support.html)
- [Gitパッケージの依存](https://docs.unity3d.com/6000.3/Documentation/Manual/upm-git.html)
- [ローカルパッケージの参照](https://docs.unity3d.com/6000.3/Documentation/Manual/upm-localpath.html)
- [パッケージのテスト](https://docs.unity3d.com/6000.3/Documentation/Manual/cus-tests.html)
- [asmdefの設定](https://docs.unity3d.com/6000.3/Documentation/Manual/class-AssemblyDefinitionImporter.html)
