# Unityでの道路の表示 実装計画

> **実行するエージェントへ:** superpowers:subagent-driven-development または superpowers:executing-plans を使い、タスクごとに進める。進み具合は、各手順のチェックボックス（`- [ ]`）に記録する。

**目標:** シーンに置いた道路網が、白線、縁石、歩道の付いた立体として表示され、保存して開き直しても同じ形に戻るようにする。

**仕組み:** シーンに置く `RoadNetworkComponent` が `RoadNetwork` を持ち、Coreの結果をUnityのメッシュへ移して、道路ごとの部品として並べる。部品は保存せず、有効になるたびに作り直す。道路の種類と材質は、シーンをまたいで使えるアセットにする。

**使うもの:** Unity 6000.3.16f1、URP 17.3.0（付属の材質だけ）、Unity Test Framework、C# 9.0

**設計書:** [2026-12-24-hand-drawn-road-design.md](../specs/2026-12-24-hand-drawn-road-design.md)。この計画は「作る順番」の2つ目だけを扱う。

**あとの計画に回すもの:** マウスで引く操作と、大きな道路網で元に戻すときの速さは「引く道具」。種類の編集画面と、道路に置く物は「種類を作る画面」。

## 全体の制約

- 名前空間とアセンブリ名は `RoadGenerator.UnityRuntime` と `RoadGenerator.UnityEditorTools`。1ファイル1型、ファイル名は型名と同じ。privateフィールドは `_camelCase`（`[SerializeField]` も同じ）。
- 置き場所は `Packages/com.eyunya11.roadgenerator/`（以下 `Pkg/`）。配布しない道具は `UnityProject/Assets/Tools/Editor/`（以下 `Tools/`、名前空間は `RoadGenerator.DevTools`）。
- 形の計算はCoreだけで行う。Unity側は、結果を移すだけにする。Coreに `UnityEngine` を入れない。
- `RoadGenerator.UnityRuntime` は `UnityEditor` のアセンブリを参照しない。`#if UNITY_EDITOR` は、再描画を頼む1か所だけに使う。
- パッケージはURPに依存させない。付属の材質だけがURPのシェーダーを使う。
- 作った部品とメッシュは、シーンにもプレハブにも保存しない。
- ブランチは `feature/road-display`。git worktreeは使わない。コミットメッセージは日本語。
- Unityのテストは、CLAUDE.mdのEditModeのコマンドをGit Bashから実行する。**先に `tasklist | grep -i "^Unity.exe"` で、エディタが開いていないことを確かめる。** 結果は `UnityProject/Logs/test-results.xml`（失敗0）と `test.log`（`error CS` なし）で見る。以下「Unityのテスト」と書く。
- ファイルを足したタスクでは、Unityのテストのあとにできた `.meta` も同じコミットに入れ、`bash tools/check-meta.sh` の終了コード0を確かめる。

## 先に試して分かったこと（2026-12-24、捨てる試作で確認）

- `RoadNetwork` と `RoadType` は、シーン、アセット、JSONのどれでも値が変わらずに保存できた。別の入れ物は要らない。
- 部品に付ける目印は `DontSaveInEditor | DontSaveInBuild | HideInHierarchy | NotEditable`。部品はシーンに書き込まれなかった。
- `OnDisable` で全部消し、`OnEnable` で作り直す形で、無効化、シーンの切り替え、開き直しのあとに残り物は出なかった。
- Ctrl+Dで複製すると、部品も一緒に写る。写った部品は、複製先の `OnEnable` で消す。
- 元に戻すと `OnValidate` が呼ばれる。`OnValidate` の中では部品を作れないので、印だけ付けて次の `Update` で作り直す。
- メッシュは `SetVertices`、`SetNormals`、`SetUVs`、`SetTriangles` で作る。`SetVertexBufferData` を使った試作では、大きさの値がおかしくなり、道路が消えた。
- 速さ: 1 km、角10個、街の2車線で、3段階の粗さと当たり判定まで含めて約11 ms（最初の1回は約30 ms）。目標は50 ms。
- 画面を出さない実行でも、カメラの絵をPNGに保存できた。見た目の1回目の確認は、Claudeがこの絵で行う。

## 見落としやすい点

どれも、担当するタスクの手順にテストを入れてある。

1. 道路網を複製して片方を消す: もう片方の表示が壊れない（タスク4）。
2. 種類の一覧や材質が空、または一覧の中に空の欄がある: 例外を出さず、作れるものを表示する（タスク3、4）。
3. gitの合流などで番号が重なったデータ: 知らせ、次に足す道路の番号は重ねない（タスク1）。
4. 原点から100 km離れた道路: 位置のずれが1 cm以内（タスク4）。
5. つかんで動かしている間のように、続けて何度も作り直す: 部品とメッシュが増え続けない（タスク5）。

---

### Task 1: 読み込んだデータの確認を増やす（Core）

**ファイル:**

- 変更: `Pkg/Runtime/Core/Network/NetworkProblemKind.cs`、`RoadNetworkValidator.cs`、`RoadNetworkEditor.cs`
- テスト: `tests/RoadGenerator.Core.Tests/RoadNetworkValidatorTests.cs`、`RoadNetworkEditorTests.cs`

**受け渡し:**

- 出す: `NetworkProblemKind.DuplicateId`（点と道路を通して、同じ番号が2回以上ある）、`NetworkProblemKind.MissingHostRoad`（`OnRoadId` の道路がない）
- 出す: `RoadNetworkEditor` のコンストラクタは、`NextId` が使用中の最大の番号以下なら、最大の番号 + 1 に上げる。ただし `Version` が新しいデータは変えない

- [x] **手順1: 失敗するテストを書く**

```csharp
// 道路2本が同じ番号 → DuplicateId が1件、RoadId はその番号
// 点と道路が同じ番号 → DuplicateId が1件
// OnRoadId = 99 で、99の道路がない → MissingHostRoad が1件、NodeId はその点
// NextId = 1 に戻した道路網で AddRoad → 成功し、すべての番号が別々
// Version = CurrentVersion + 1 で RoadNetworkEditor を作る → NextId は変わらない
```

- [x] **手順2: 失敗を確かめる** `dotnet test` → `DuplicateId` がないというコンパイルエラー
- [x] **手順3: 書く**
- [x] **手順4: 成功を確かめる** `dotnet test` → 失敗0
- [x] **手順5: コミット** `重なった番号と、付く相手のない点を見つける`

---

### Task 2: Unityのメッシュへの変換

**ファイル:**

- 作成: `Pkg/Runtime/Unity/RoadGenerator.UnityRuntime.asmdef`（参照は `RoadGenerator.Core` だけ）、`VectorConversion.cs`、`RoadMeshConverter.cs`
- 変更: `Pkg/package.json`（`"dependencies": { "com.unity.modules.physics": "1.0.0" }` を足す。当たり判定に要るため）、`Pkg/Tests/Editor/RoadGenerator.UnityEditorTools.Tests.asmdef`（`RoadGenerator.UnityRuntime` を参照）
- テスト: `Pkg/Tests/Editor/RoadMeshConverterTests.cs`

**受け渡し:**

- 出す: `static class VectorConversion`。`Vector3 ToVector3(this Vec3)`、`Vec3 ToVec3(this Vector3)`
- 出す: `static class RoadMeshConverter`。`Mesh ToMesh(RoadMeshChunk chunk, bool isForDisplay)`。`Parts` の順にサブメッシュを1つずつ作り、番号は32ビット。`isForDisplay` なら接線も計算する（差し替えた材質で凹凸の画像を使えるようにするため）。当たり判定用は、サブメッシュを1つにまとめる

- [x] **手順1: 失敗するテストを書く**

```csharp
// 街の2車線、100 mの直線、Realistic の最初の区切り
// subMeshCount == Parts.Count。各サブメッシュの三角形の数 == Indices.Length / 3
// 頂点の数 == 全 Parts の Positions.Length / 3。最後の Part の最初の頂点が、元の値と一致
// bounds: 中心と大きさが有限で、頂点から求めた範囲と 1e-3 以内で一致（試作で見つけた不具合を防ぐ）
// isForDisplay = true → tangents の数 == 頂点の数。false → subMeshCount 1、tangents 0
```

- [x] **手順2: 失敗を確かめる** Unityのテスト → `RoadMeshConverter` がないという `error CS`
- [x] **手順3: 書く**
- [x] **手順4: 成功を確かめる** Unityのテスト → 失敗0
- [x] **手順5: コミット** `道路の計算結果をUnityのメッシュに変換`

---

### Task 3: 道路の種類と材質のアセット

**ファイル:**

- 作成: `Pkg/Runtime/Unity/RoadTypeAsset.cs`、`RoadTypeCatalog.cs`、`RoadMaterialSet.cs`
- 作成: `Tools/StandardAssetBuilder.cs`（下のアセットを作る。もう一度実行すると中身だけを直し、GUIDは変えない）
- 作成（道具で作る）: `Pkg/Runtime/Unity/Standard/` の `Types/*.asset`（5つ。ファイル名は種類の `Id`）、`Materials/*.mat`（9つ）、`RoadTypeCatalog.asset`、`RoadMaterialSet.asset`
- テスト: `Pkg/Tests/Editor/RoadAssetTests.cs`

**受け渡し:**

- 出す: `RoadTypeAsset : ScriptableObject`。`RoadType Type { get; set; }`
- 出す: `RoadTypeCatalog : ScriptableObject, IRoadTypeSource`。`List<RoadTypeAsset> Types`、`RoadType Find(string id)`（空の欄は飛ばす。同じ番号があれば先のもの）
- 出す: `RoadMaterialSet : ScriptableObject`。`SurfaceKind` ごとの材質と、種類が見つからない道路用の材質。`Material For(SurfaceKind surface)`、`Material Missing { get; }`
- 3つとも `[CreateAssetMenu(menuName = "Road Generator/…")]` を付ける

材質はどれも URP/Lit で、なめらかさ0.1。色はこの計画での提案。

| 材質 | 色 | 材質 | 色 |
|---|---|---|---|
| Asphalt | `#4A4A4D` | Sidewalk | `#A39E94` |
| WhiteLine | `#E8E8E3` | Median | `#708054` |
| OrangeLine | `#E08A1F` | Gutter | `#8F8F8A` |
| Kerb | `#B5B3AD` | Side | `#7A7369` |
| Missing | `#9E9E9E` | | |

- [x] **手順1: 失敗するテストを書く**

```csharp
// 付属の一覧の5つが、StandardRoadTypes.All と同じ順番、同じ中身（JsonUtility.ToJson で比べる）
// 付属の材質の組: すべての SurfaceKind と Missing に材質がある
// Find: null の欄がある一覧でも例外が出ない。ない番号は null
// 保存と読み込み: 帯の幅を 3.1、KerbHeight を 1/3 に変えたアセットを保存し、読み直して同じ値
```

- [x] **手順2: 失敗を確かめる** Unityのテスト → 型がないという `error CS`
- [x] **手順3: 3つの型と道具を書き、アセットを作る**

```bash
"/c/Program Files/Unity/Hub/Editor/6000.3.16f1/Editor/Unity.exe" -batchmode -quit -projectPath "$(pwd -W)/UnityProject" -executeMethod RoadGenerator.DevTools.StandardAssetBuilder.Build -logFile "$(pwd -W)/UnityProject/Logs/build-assets.log"
```

- [x] **手順4: 成功を確かめる** Unityのテスト → 失敗0。道具をもう一度実行し、`git status` で変更が出ないこと
- [x] **手順5: コミット** `道路の種類と材質のアセットを追加`

---

### Task 4: 道路網の表示

**ファイル:**

- 作成: `Pkg/Runtime/Unity/RoadNetworkComponent.cs`、`RoadView.cs`（`internal`。道路1本分の部品）
- テスト: `Pkg/Tests/Editor/RoadNetworkComponentTests.cs`

**受け渡し:**

- 使う: `RoadMeshConverter.ToMesh`、`RoadTypeCatalog`、`RoadMaterialSet`、`RoadNetworkValidator.Validate`
- 出す: `[ExecuteAlways] [SelectionBase] sealed class RoadNetworkComponent : MonoBehaviour`
  - `RoadNetwork Network { get; set; }`、`RoadTypeCatalog Types { get; set; }`、`RoadMaterialSet Materials { get; set; }`、`MeshQuality Quality { get; set; }`。値を入れたら作り直す
  - `void RebuildAll()`、`IReadOnlyList<NetworkProblem> Problems { get; }`

**決まり:**

- 部品の並び: 道路網 → 道路（位置は `RoadMesh.Origin`）→ 100 mの区切り（`LODGroup`）→ 粗さ0、1、2。レイヤーは道路網と同じにする。
- 切り替える距離は150 mと500 m（視野角60度のとき）。切り替えの値は `LODGroup.size / (2 × 距離 × tan 30°)`。1を超えたら1にし、2つ目は必ず1つ目より小さくする。いちばん粗い形は、どれだけ遠くても消さない。粗い形の誤差が、画面の1画素くらいに収まる距離として選んだ。Unityの品質設定の「LOD Bias」で伸び縮みする。
- 種類の一覧が空なら `StandardRoadTypes.All` を使う。種類が見つからない道路は、全部の面を `Missing` の材質にする。
- `RoadShapeBuilder.Build` が null の道路は表示しない。番号が重なった道路は、先のものだけを表示する。
- `Version` が新しいデータは、何も表示しない。
- 問題があれば、`OnEnable` で1つの `Debug.LogWarning` にまとめて知らせる。

- [x] **手順1: 失敗するテストを書く**

```csharp
// 街の2車線250 m → 道路の部品1、区切り3、それぞれ LODGroup の段階が3。最後の段階の値は0
// 100 mの区切りの切り替えの値: LODGroup.size / (2 * 150 * tan30°) と 1e-3 以内で一致し、大きい順
// 材質: サブメッシュの順番どおりに Materials.For(Surface) が入る
// 種類なし "unknown" → 全部の材質が Missing、Problems に MissingType、道路の TypeId は "unknown" のまま
// Types と Materials が null → 例外なしで表示（材質は null）
// Version = 2 → 部品0、Problems に NewerVersion
// 100 km先（X = 100000.123）の道路 → 道路の部品の位置が、元の値と 0.01 以内
// 保存: シーンに保存して開き直す → 部品の数が同じ。シーンのファイルに "LODGroup" と "Mesh:" で始まる項目がない
// 無効化 → 部品とメッシュの数が作る前に戻る。有効化 → また表示される
// 複製: Object.Instantiate → 部品の数は元と同じ（2倍にならない）。複製を消しても、元の sharedMesh は残る
// プレハブとして保存 → プレハブの子は0
```

- [x] **手順2: 失敗を確かめる** Unityのテスト → 型がないという `error CS`
- [x] **手順3: 書く**
- [x] **手順4: 成功を確かめる** Unityのテスト → 失敗0
- [x] **手順5: コミット** `シーンに置いた道路網を立体で表示`

---

### Task 5: 当たり判定、編集、変更の反映

**ファイル:**

- 変更: `Pkg/Runtime/Unity/RoadNetworkComponent.cs`、`RoadView.cs`、`RoadTypeAsset.cs`、`RoadTypeCatalog.cs`、`RoadMaterialSet.cs`
- テスト: `Pkg/Tests/Editor/RoadNetworkEditingTests.cs`

**受け渡し:**

- 出す（`RoadNetworkComponent` に足す）:
  - `bool HasColliders { get; set; }`（道路網全体。最初はオン）
  - `bool CanEdit { get; }`（`Version` が新しいデータなら false）
  - `EditResult Edit(Func<RoadNetworkEditor, EditResult> edit)`。成功したら `ChangedRoadIds` の道路だけを作り直す。`CanEdit` が false なら `InvalidOperationException`
  - `EditResult AddRoad(string typeId, IReadOnlyList<Vector3> points)`。点は道路網のローカル座標
  - `void Rebuild(IReadOnlyList<int> roadIds)`。なくなった道路は部品を消す

**決まり:**

- 当たり判定は `MeshQuality.Collision` の形で、区切りごとに `MeshCollider` を1つ付ける。`HasColliders` と `Road.HasCollider` の両方がオンのときだけ作る。
- `OnValidate` では印を付けるだけにし、次の `Update` で `RebuildAll` を呼ぶ。編集中は `EditorApplication.QueuePlayerLoopUpdate()` で `Update` を促す。
- 種類、一覧、材質のアセットが変わったら（`OnValidate`）、有効な道路網すべてに印を付ける。

- [x] **手順1: 失敗するテストを書く**

```csharp
// 当たり判定: 道路の真上から Physics.Raycast（先に Physics.SyncTransforms）→ 当たる。高さは 0.01 以内
// HasColliders = false → MeshCollider 0。Road.HasCollider = false → その道路だけ0
// AddRoad: 点3つ → Success、部品1。0.3 mの道路 → TooShort で、部品は変わらない
// Edit: 離れた2本の片方の端を動かす → 動かしていない道路の sharedMesh は同じもののまま
// Edit で RemoveRoad → その道路の部品が消える
// Version = 2 → CanEdit は false。Edit は InvalidOperationException を投げ、JsonUtility.ToJson(Network) が前と同じ
// 元に戻す: Undo.RecordObject → AddRoad → Undo.PerformUndo → yield return null → 部品の数が前と同じ
// 種類のアセットの帯の幅を SerializedObject で 3 → 4 に変える → yield return null → 道路の幅が 1 m 広がる
// 20回続けて MoveNode → 部品とメッシュの数が、1回目のあとと同じ
// 速さ: 1 km、角10個、街の2車線の RebuildAll。慣らしたあと5回の中央の値を TestContext に書く。500 ms未満
```

- [x] **手順2: 失敗を確かめる** Unityのテスト → `AddRoad` がないという `error CS`
- [x] **手順3: 書く**
- [x] **手順4: 成功を確かめ、速さを読む** Unityのテスト → 失敗0。速さを `progress.md` に書く。設計書の目標は50 ms。超えたら、いちばん時間のかかる所を直してから進む
- [x] **手順5: コミット** `当たり判定と、変更した道路だけの作り直しを追加`

---

### Task 6: 置くためのメニュー、設定の画面、保存の見張り

**ファイル:**

- 作成: `Pkg/Editor/RoadGenerator.UnityEditorTools.asmdef`（エディタだけ。参照は Core と UnityRuntime）、`RoadNetworkMenu.cs`、`RoadNetworkComponentEditor.cs`、`ProblemText.cs`、`NewerVersionSaveGuard.cs`
- 変更: `Pkg/Tests/Editor/RoadGenerator.UnityEditorTools.Tests.asmdef`
- テスト: `Pkg/Tests/Editor/RoadEditorToolsTests.cs`

**受け渡し:**

- 出す: メニュー「GameObject/Road Generator/道路網」。`static GameObject RoadNetworkMenu.Create()`。付属の種類と材質が入った道路網を作り、選ぶ。Ctrl+Zで消える
- 出す: Inspector。道路の本数、`Problems` の一覧、「リアル寄り」「低品質寄り」のボタン、画質の項目、種類、材質、当たり判定。`_network` の中身は出さない
- 出す: `static string ProblemText.For(NetworkProblem problem)`（日本語の1行。例「道路 12: 種類が見つかりません。代わりの種類で表示しています」）
- 出す: `NewerVersionSaveGuard : AssetModificationProcessor`。新しい版の道路網があるシーンを保存の対象から外し、理由を `Debug.LogError` で知らせる。知らないデータを消さないため、そのシーンは丸ごと保存できなくなる。プレハブは対象にしない

- [x] **手順1: `unity:using-unity` の `references/ui/ui.md` を読み、Inspectorの作り方を決める**
- [x] **手順2: 失敗するテストを書く**

```csharp
// RoadNetworkMenu.Create() → Types に5種類、Materials が付属のもの。Undo.PerformUndo で消える
// ProblemText.For: すべての NetworkProblemKind で空でない文字列。番号の入る種類は、その番号を含む
// 画質: 「低品質寄り」を選ぶ → CurveError 0.05、Crown false。Undo で戻る
// 保存の見張り: Version = 2 のシーンを SaveScene → false、ファイルの中身が前と同じ、エラーが1つ（LogAssert.Expect）
// Version = 1 のシーンは、いつもどおり保存できる
```

- [x] **手順3: 失敗を確かめる** Unityのテスト → 型がないという `error CS`
- [x] **手順4: 書く**
- [x] **手順5: 成功を確かめる** Unityのテスト → 失敗0
- [x] **手順6: コミット** `道路網を置くメニューと設定の画面を追加`

---

### Task 7: 見本のシーンと見た目の確認

**ファイル:**

- 作成: `Tools/SampleSceneBuilder.cs`、`Tools/ScenePhotographer.cs`
- 作成（道具で作る）: `UnityProject/Assets/Scenes/RoadTypes.unity`。Unityが `ProjectSettings/SceneTemplateSettings.json` を作ったら、一緒にコミットする
- 変更: `docs/claude/progress.md`、`CLAUDE.md`

**受け渡し:**

- 出す: `SampleSceneBuilder.Build()`、`ScenePhotographer.TakeAll()`（どちらも `-executeMethod` で呼ぶ。写真は `UnityProject/Logs/photos/*.png`、1600×900）

**見本の中身:**

- 5種類を、設計書の表の順に左から並べる。X は 0、40、75、100、125。
- 点はどれも (X, 0, 0)、(X, 0, 120)、(X+60, 0, 220)、(X+60, 6, 360)。まっすぐな所、カーブ、坂が1本で見られ、警告が出ない形にする。
- 街の2車線には、場所ごとの変更を入れる。左の縁石なし 40–60 m、オレンジの中央線 60–110 m。
- X = 150 に、種類が見つからない道路を1本置く。
- 地面の板（高さ −0.3 m）、太陽の光、全体が見えるカメラを置く。

- [x] **手順1: 2つの道具を書き、シーンを作って写真を撮る**（タスク3のコマンドの `-executeMethod` を替えて実行）
- [x] **手順2: 写真をClaudeが見て確かめる** 写真は4枚。全体、大通りを歩く人の高さから、街の2車線の縁石の切れ目とオレンジの線、同じ場所の低品質寄り。次を確かめる
  - 白線の位置と間隔、縁石の段差、歩道、分離帯が、種類の表どおり
  - 縁石の切れ目が斜めに下がる。オレンジの線が範囲の中だけ
  - 面の抜け、裏返り、ちらつきの元になる重なりがない。種類なしの道路が明るい灰色
- [x] **手順3: 全部のテスト** `dotnet test`、Unityのテスト → 失敗0。`bash tools/check-meta.sh` → 終了コード0
- [x] **手順4: 進捗と資料を更新し、コミット** `5種類の道路を並べた見本のシーンを追加`。CLAUDE.mdの「実行・確認」に、写真を撮るコマンドと「1回目の確認は写真、最後の確認はユーザー」を書く（100行以内）

---

## 仕上げ

全体のレビューのあと、`feature/road-display` からPRを作る。マージはユーザーが行う。PRには写真で確かめた内容を書き、次の確認をユーザーに頼む。

1. Unity Hubで `UnityProject` を開き、`Assets/Scenes/RoadTypes` を開く。5種類の見た目を確かめる。
2. 道路網を選び、「低品質寄り」と「リアル寄り」を切り替える。
3. 近づいたり離れたりして、形の切り替わりが気にならないかを見る。
4. 再生しても、同じ道路が表示されるかを見る。
