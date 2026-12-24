# 道路を引く道具 実装計画

> **実行するエージェントへ:** superpowers:subagent-driven-development または superpowers:executing-plans を使い、タスクごとに進める。進み具合は、各手順のチェックボックス（`- [ ]`）に記録する。

**目標:** Unityの編集画面（Scene）でクリックを続けて道路を引けるようにする。吸い付き、できあがりの表示、Ctrl+Z、高さの変更、2本同時の平行まで入れる。

**仕組み:** 吸い付きと引く途中の計算はCoreに置き、Unity側はマウスとキーを渡して結果を描くだけにする。引いている間は、道路網の写しに今の線を足した「できあがり」を仮の表示として見せる。引き終えたときに初めて、本物のデータを1回の操作として変える。

**使うもの:** Unity 6000.3.16f1（`EditorTool`、`Overlay`、`Undo`）、Unity Test Framework、C# 9.0

**設計書:** [2026-12-24-hand-drawn-road-design.md](../specs/2026-12-24-hand-drawn-road-design.md)。この計画は「作る順番」の3つ目「引く道具」の前半だけを扱う。

**2つに分ける理由:** 「引く道具」は、引く機能と、引いたあとに直す機能からなる。直す機能がなくても、引く機能だけで使って確かめられる。引き心地はユーザーにしか確かめられないので、先に引く機能だけを1つのPRにする。

**次の計画に回すもの:** 角、端、まっすぐな所、カーブをつかんで直す。右クリックのメニュー（種類、半径、細かく直す、切り離す、削除）。Deleteで道路を消す。まとめて選ぶ（M1）、制御点（M4）、高さの微調整（M6）、ゆっくり動かす（M7）。

## 全体の制約

- 名前空間とアセンブリ名は `RoadGenerator.Core`、`RoadGenerator.UnityRuntime`、`RoadGenerator.UnityEditorTools`。1ファイル1型、ファイル名は型名と同じ。privateフィールドは `_camelCase`。
- 置き場所は `Packages/com.eyunya11.roadgenerator/`（以下 `Pkg/`）。Coreのテストは `tests/RoadGenerator.Core.Tests/`、Unityのテストは `Pkg/Tests/Editor/`。
- Coreは .NET Standard 2.1 と C# 9.0。`UnityEngine` とNuGetパッケージに依存させない。`record` と `init` は使わない。
- 長さはメートル、角度はラジアン、座標は倍精度。Yが上の左手系。Coreに渡す位置は、道路網から見た位置（ローカル座標）にする。
- 画面の文は日本語。CS2やMODの文章、画像、コードは使わない。
- ブランチは `feature/road-drawing`。git worktreeは使わない。コミットメッセージは日本語。
- Unityのテストは、CLAUDE.mdのEditModeのコマンドをGit Bashから実行する。**先に、エディタで `UnityProject` を開いていないことを確かめる。開いていたら、閉じてもらう。勝手に終了させない。** 結果は `UnityProject/Logs/test-results.xml`（失敗0）と `test.log`（`error CS` なし）で見る。以下「Unityのテスト」と書く。
- ファイルを足したタスクでは、Unityのテストのあとにできた `.meta` も同じコミットに入れ、`bash tools/check-meta.sh` の終了コード0を確かめる。

## 先に試して分かったこと（2026-12-24、一時的なプロジェクトで確認）

`SceneView.SendEvent` で入力を送り、画面を出さない実行で確かめた。実際のマウスでは試していない。

- **右クリック:** 道具の `OnToolGUI` は、標準のメニューと視点の操作より先に入力を受け取る。`MouseDown` は使わずに残し、動かさずに離した `MouseUp` だけを `Use()` すると、標準のメニューは出ず、右のドラッグでは今までどおり視点が動き始めた。
- **視点の操作中の見分け方:** 右のドラッグが始まると、`GUIUtility.hotControl` が0以外になる。
- **Ctrl+Z:** キーは横取りしない。置いた点を持つ `ScriptableObject` を `Undo.RecordObject` に入れれば、Ctrl+Zとやり直しで1点ずつ動く。点を置くたびに `Undo.IncrementCurrentGroup()` を先に呼ぶ。
- **引き終わりと中止:** `Undo.ClearUndo(点の入れ物)` で、点の記録だけが消える。何も起きないCtrl+Zは残らず、途中でした別の操作の記録も残る。`RevertAllDownToGroup` や `CollapseUndoOperations` は、途中の別の操作を巻き込むので使わない。
- **Delete:** 道具を使っている間に押すと、`ValidateCommand` と `ExecuteCommand` の `SoftDelete` が届く。受け取らないと、選択中の道路網のオブジェクトごと消えた。`Use()` すると残った。
- Enter、PageUp、Escは、`KeyDown` として届いた。

## 見落としやすい点

どれも、担当するタスクの手順にテストを入れてある。

1. 道具を使っている間のDeleteとCtrl+X: 道路網のオブジェクトを消さない（タスク8）。
2. 引いている途中で、選択を変える、道具を替える、道路網を消す: 仮の表示が残らず、例外も出ない（タスク8）。
3. 動かした、または回した道路網: マウスの下に引ける（タスク8）。
4. 高架の道路を斜め上から見て、その端や途中を狙う: 下の地面ではなく、見えている道路に吸い付く（タスク4、5）。
5. 道路が多いシーンでの元に戻す: 変わった道路だけを作り直す（タスク3）。

---

### Task 1: 角の決め方を指定して引く、当たり判定の違う道路をまとめない（Core）

**ファイル:**

- 変更: `Pkg/Runtime/Core/Network/RoadNetworkEditor.cs`
- テスト: `RoadNetworkEditorTests.cs`

**受け渡し:**

- 出す: `EditResult AddRoad(string typeId, Vec3 start, IReadOnlyList<RoadCorner> corners, Vec3 end)`。渡した角は写して使う。今の `AddRoad(string, IReadOnlyList<Vec3>)` は、これを呼ぶ形にする
- 変える: 2本の `HasCollider` が違うときは、1本にまとめない（「形の計算」で見送った点の1つを直す）

- [ ] **手順1: 失敗するテストを書く**

```csharp
// AddRoad(City, (0,0,0), [Fixed 半径10 の角 (50,0,0)], (50,0,50))
//   → 角の Mode は Fixed、Radius は 10。渡した角をあとで変えても、道路は変わらない
// 角の位置が始点と同じ → その角を省く。角の Radius が NaN → EditError.NotFinite で、道路網は変わらない
// HasCollider = false の道路 (0,0)-(50,0) の続きに (50,0)-(100,0) を引く
//   → 道路は2本のまま、点を共有する。1本目の HasCollider は false のまま
```

- [ ] **手順2: 失敗を確かめる** `dotnet test` → 新しい `AddRoad` がないというコンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** `dotnet test` → 失敗0
- [ ] **手順5: コミット** `角の決め方を指定して道路を引けるようにする`

---

### Task 2: 2つの道路網の違いを見つける（Core）

**ファイル:**

- 作成: `Pkg/Runtime/Core/Network/RoadNetworkDiff.cs`
- テスト: `RoadNetworkDiffTests.cs`

**受け渡し:**

- 出す: `static class RoadNetworkDiff`。`IReadOnlyList<int> ChangedRoadIds(RoadNetwork before, RoadNetwork after)`。小さい順。足した道路、消えた道路、中身が変わった道路、端の点の位置が変わった道路の番号を返す。同じ番号の道路が2本以上あれば、先のものだけを比べる（表示と同じ決まり）

- [ ] **手順1: 失敗するテストを書く**

```csharp
// 同じ道路網の Clone → 空
// 1本を足す、1本を消す、1本の端を動かす → それぞれ、その道路だけ
// 2本が共有する点を動かす → 2本とも
// Road、RoadCorner、RoadRange の公開フィールドを、リフレクションで1つずつ別の値にする → どれも、その道路が出る
//   （あとでフィールドを足したときに、比べ忘れると失敗するようにするため）
```

- [ ] **手順2: 失敗を確かめる** `dotnet test` → `RoadNetworkDiff` がないというコンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** `dotnet test` → 失敗0
- [ ] **手順5: コミット** `2つの道路網を比べて、変わった道路を見つける`

---

### Task 3: 元に戻したとき、変わった道路だけを作り直す

**ファイル:**

- 変更: `Pkg/Runtime/Unity/RoadNetworkComponent.cs`
- テスト: `Pkg/Tests/Editor/RoadNetworkEditingTests.cs`

**受け渡し:**

- 使う: `RoadNetworkDiff.ChangedRoadIds`
- 変える: `OnValidate` のあとの `Update` は、最後に表示した道路網の写しと比べ、変わった道路だけを `Rebuild` する。種類の一覧、材質、画質、当たり判定、レイヤーのどれかが最後の表示から変わっていれば、今までどおり全部を作り直す
- 変えない: `MarkDirty` と `MarkAllDirty` は、全部を作り直す（種類や材質のアセットの中身が変わったときに使うため）

- [ ] **手順1: 失敗するテストを書く**

```csharp
// TwoRoads を表示 → Undo.RecordObject して1本目を動かす → Undo.PerformUndo → 1フレーム待つ
//   → 1本目の部品は作り直され、2本目の部品は同じ Transform のまま。1本目の形は動かす前と同じ
// 続けて Undo.PerformRedo → 同じく、2本目の部品はそのまま
// SerializedObject で _hasColliders を false → 両方が作り直され、MeshCollider は0個
// SerializedObject で _quality.CurveError を変える → 両方が作り直される
```

- [ ] **手順2: 失敗を確かめる** Unityのテスト → 1つ目で、2本目の部品が作り直されていて失敗する
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** Unityのテスト → 失敗0
- [ ] **手順5: コミット** `元に戻したとき、変わった道路だけを作り直す`

---

### Task 4: 画面から指した道路を見つける（Core）

**ファイル:**

- 作成: `Pkg/Runtime/Core/Drawing/RoadIndex.cs`、`RoadHit.cs`、`Ray3.cs`
- テスト: `RoadIndexTests.cs`

**受け渡し:**

- 出す: `readonly struct Ray3(Vec3 origin, Vec3 direction)`。向きは長さ1にそろえる。`Vec3 PointAt(double t)`、`double GapTo(Vec3 point)`（光線との最短の離れ。後ろ側の点では、始点からの距離）
- 出す: `readonly struct RoadHit { int RoadId; double Distance; Vec3 Position; double RayDistance }`。`Position` は中心線の上、`RayDistance` は光線の始点から路面までの距離
- 出す: `sealed class RoadIndex(RoadNetwork network, IRoadTypeSource types)`。`RoadNetwork Network`、`RoadShape Shape(int roadId)`（なければ null）、`double HalfWidth(int roadId)`（左右の広いほう）、`IEnumerable<int> Near(Vec2 position, double reach)`、`bool TryPick(Ray3 ray, out RoadHit hit)`。`void Refresh(IEnumerable<int> changedRoadIds)`。形は初めて要るときに計算し、覚えておく。`Refresh` は、渡した番号の道路だけを忘れる

`TryPick` は、中心線を5 m以下に分けた、道路の幅の帯（四角形を三角形2枚に分けたもの）と光線の交点を求め、いちばん手前を返す。カーブでは、曲線とのずれが0.1 mに収まる細かさで分ける。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// 街の2車線 (0,0,0)-(100,0,0)。真上 (30, 50, 2) から下へ → RoadId、Distance 30、Position (30,0,0)、RayDistance 50
// 幅の外 (30, 50, 半分の幅 + 0.1) から下へ → false
// 高さ6 mの道路の下に、地面の道路が交差 → 真上からは高いほう、下から上向きなら低いほう
// 高さ6 mの直線道路を、水平から20度で見下ろして中心線の30 mの所を狙う → Distance 30 ± 0.05
// 半径の小さいカーブの真ん中を真上から → Position と Shape.PointAt(Distance) の差が 0.1 m 以内
// 端の点がない道路、種類の見つからない道路が混ざる → 例外を出さない
// 道路を動かして Refresh([その番号]) → 新しい位置で見つかる。ほかの道路の Shape は同じインスタンスのまま
// 1 kmの道路100本: 最初の1回を除き、TryPick 1回が5 ms以内
```

- [ ] **手順2: 失敗を確かめる** `dotnet test` → `RoadIndex` がないというコンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** `dotnet test` → 失敗0
- [ ] **手順5: コミット** `画面から指した道路を見つける`

---

### Task 5: 吸い付き（Core）

**ファイル:**

- 作成: `Pkg/Runtime/Core/Drawing/RoadSnapper.cs`、`SnapQuery.cs`、`SnapResult.cs`、`SnapKind.cs`、`SnapGuide.cs`
- テスト: `RoadSnapperTests.cs`

**受け渡し:**

- 使う: `RoadIndex`、`Ray3`、`RoadHit`
- 出す: `enum SnapKind { None, RoadEnd, RoadMiddle, RoadSquare, Straight, Square, Diagonal, Parallel, ParallelSquare, Extension, SameLength, AxisX, AxisZ }`
- 出す: `sealed class SnapQuery { Ray3 Ray; Vec3 Ground; double HeightOffset; double Reach; bool IsFree; IReadOnlyList<Vec3> Points; Vec2? StartDirection }`。`Ground` は光線が地面に当たった位置、`Reach` は画面の9画素に当たる長さ、`IsFree` はShiftを押しているか、`Points` は置いた点、`StartDirection` は道路から引き始めたときの向き
- 出す: `sealed class SnapResult { Vec3 Position; SnapKind Kind; SnapKind Second; int RoadId; IReadOnlyList<SnapGuide> Guides }`。`Second` は、2つの線の交点に吸い付いたときのもう一方
- 出す: `static class RoadSnapper`。`SnapResult Snap(RoadIndex index, SnapQuery query)`

もとになる位置は、光線が地面より先に道路に当たれば `Ray.PointAt(hit.RayDistance)`、当たらなければ `Ground`。候補は見本の `core.js` の `snap` と同じ考え方で選ぶ（コードは写さず、C#で書く）。順位の小さいものが勝ち、同じ順位なら近いほうにする。離れも同じなら、表と案内線の並びで先のものにする。

| 順位 | 候補 | 届く範囲 |
|---|---|---|
| 0 | 道路の端。平面ではなく、光線からの離れで測る | `Reach` × 1.3 |
| 1 | 前の点から道路へ下ろした垂線の足（`RoadSquare`）、案内線と道路の交点 | `Reach` × 1.3 |
| 2 | 案内線どうしの交点（なす角が10度以上）、案内線の上で前と同じ長さの所 | `Reach` × 1.3 |
| 3 | 道路の途中。いちばん近い中心線の上 | 道路の半分の幅と `Reach` の大きいほう |
| 4 | 案内線の上。前の点からの長さを1 m刻みにする | `Reach` + 0.5 m |
| 5 | 前と同じ長さの円の上 | `Reach` × 0.8 |
| なし | 前の点からの長さだけを1 m刻みにする | どこでも |

案内線は次のとおり。0.5度以内で同じ向きのものは、先のものだけを使う。

- 前の点から: 前の区間の向き（まっすぐ。先だけ）、それに直角、70 m以内の近い道路3本に平行と直角、前の区間から45度。どれもなければ、X方向とZ方向。
- 道路の端から: その道路をまっすぐ延ばした線（延長線。先だけ）。

高さは、道路に吸い付いたらその道路の高さ、ほかは `Ground.Y + HeightOffset`。`IsFree` なら吸い付きも1 m刻みもせず、`Ground` に `HeightOffset` を足した位置を返す。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// 道路は街の2車線 (0,0,0)-(100,0,0)、Reach = 1、真上からの光線。表の順位ごとに1つずつ
// (100.8, 0.9) → RoadEnd、位置は (100,0,0) ちょうど。(101.4, 0) → RoadEnd ではない
// 前の点 (40,0,50)、狙い (40.8, 1) → RoadSquare、位置は (40,0,0)
// 前の点 (40,0,50)、狙い (60, 1) → RoadMiddle、位置は (60,0,0)、RoadId はその道路
// 前の2点 (0,0,50) (20,0,50)、狙い (45.3, 50.6) → Straight、位置は (45,0,50)
// 同じ2点、狙い (20.5, 63.2) → Square、(20,0,63)。狙い (30.2, 59.9) → Diagonal、前の点からの長さは整数
// 同じ2点、狙い (40.3, 50.2) → 2つ目は SameLength、位置は (40,0,50)
// 前の点 (150,0,30)、狙い (150.4, 0.5) → Extension と、もう一方の案内線との交点。Kind と Second の両方が入る
// 高さ6 mの道路の端を、30度の斜めから狙う（光線は端から0.5 m、Ground は端から約10 m離れる）→ RoadEnd、Y は 6
// HeightOffset = 5、道路から遠い所 → Y は Ground.Y + 5。道路の途中 → Y は道路の高さ
// IsFree → Kind は None、位置は Ground + HeightOffset のまま
// 道路が1本もない、前の点もない → Kind は None、位置は Ground + HeightOffset
// 同じ入力を2回 → 同じ結果。どの結果も数値で、案内線の向きの長さは1
```

- [ ] **手順2: 失敗を確かめる** `dotnet test` → `RoadSnapper` がないというコンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** `dotnet test` → 失敗0
- [ ] **手順5: コミット** `道路の端、途中、案内線への吸い付きを追加`

---

### Task 6: 引く途中の状態と、できあがりの計算（Core）

**ファイル:**

- 作成: `Pkg/Runtime/Core/Drawing/RoadDraft.cs`、`RoadDrawing.cs`、`DrawingPreview.cs`、`ParallelLine.cs`
- テスト: `RoadDrawingTests.cs`、`ParallelLineTests.cs`

**受け渡し:**

- 使う: タスク1の `AddRoad`、`RoadNetworkEditor.ChangedRoadIds`、`RoadChecker.Check`
- 出す: `[Serializable] class RoadDraft { string TypeId; List<Vec3> Points; double StartX; double StartZ; bool IsParallel; double ParallelGap }`。`StartX` と `StartZ` は、道路から引き始めたときの向き（なければ両方0）。`Vec2` はUnityで保存できないので、数値で持つ。`ParallelGap` は中心どうしの間隔で、正なら進む向きの右、負なら左
- 出す: `static class RoadDrawing`
  - `DrawingPreview Preview(RoadNetwork network, IRoadTypeSource types, RoadDraft draft, Vec3 aim)`: 道路網の写しに、置いた点と `aim` を結んだ道路を足す。元の道路網は変えない
  - `EditResult Commit(RoadNetworkEditor editor, RoadDraft draft)`: 置いた点だけで道路を作る
- 出す: `sealed class DrawingPreview { RoadNetwork Network; IReadOnlyCollection<int> ChangedRoadIds; EditError Error; double Length; double Angle; double Radius; double Grade; IReadOnlyList<RoadWarning> Warnings; int RoadId }`
  - `Length` は最後の点から `aim` までの平面の長さ、`Angle` は前の区間からの曲がる角度（左が正。前の区間がなければ0）、`Radius` は最後に置いた角の半径（なければ無限大）、`Grade` は最後の点から `aim` までの勾配
  - 短すぎるなどで作れないときは、`Error` を入れ、`Network` は元と同じ中身、`ChangedRoadIds` は空にする
- 出す: `static class ParallelLine`。`bool TryBuild(RoadShape main, IReadOnlyList<Vec3> points, double gap, out Vec3 start, out List<RoadCorner> corners, out Vec3 end)`

平行の決まり:

- 2本目の端は、1本目の端から直角にずらす。角は、前後の区間をずらした線の交点に置く。高さは、1本目の対応する点と同じにする。
- 2本目の角は、数字で固定した半径にする。値は、1本目の角の半径に、外側なら間隔を足し、内側なら引く。これで、2本の間隔がカーブでも同じになる。
- 半径の基準にするのは、ほかの道路とまとめる前の、今引いている線だけの形。
- 内側の半径が0以下になる角では、「いつも最大」にする。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// 点 (0,0,0) と aim (50,0,0) → Error は None、Length 50、道路1本。元の道路網は変わらない
// 点 (0,0,0) (50,0,0) と aim (50,0,50) → Angle は π/2（左）、Radius は PlanSolver が作った角の半径と同じ
// 点 (0,0,0) と aim (50,5,0) → Grade 0.1。街の2車線（40 km/h）の目安7 %を超えるので、SteepGrade の警告がある
// 既存の道路の端から引く → まとまった道路の番号が ChangedRoadIds に入り、道路は1本
// 既存の道路の途中から引く → 道路は2本で、始点の OnRoadId が既存の道路
// aim が最後の点と同じ → Error は TooShort、ChangedRoadIds は空、Network の道路の数は元と同じ
// 点が1つだけで Commit → TooShort、道路網は変わらない
// Preview と、aim を点に足して Commit した結果 → 道路網の中身が同じ（JSONで比べる）
// 平行、間隔20: 直線 → 2本目は右に20 m。カーブの区間を1 mごとに調べ、2本の中心線の離れが 20 ± 0.01
// 平行、間隔 -20 → 左に20 m
// 平行、間隔が内側の角の半径より大きい → 例外を出さず、その角は Largest
// 平行の Commit → ChangedRoadIds に両方が入る。Ctrl+Z用に、1つの RoadNetworkEditor だけで終わる
// RoadDraft をJSONで保存して読み込む → 同じ値
```

- [ ] **手順2: 失敗を確かめる** `dotnet test` → `RoadDrawing` がないというコンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** `dotnet test` → 失敗0
- [ ] **手順5: コミット** `引く途中のできあがりと、2本同時の平行を計算する`

---

### Task 7: 仮の表示

**ファイル:**

- 変更: `Pkg/Runtime/Unity/RoadNetworkComponent.cs`、`RoadView.cs`
- テスト: `Pkg/Tests/Editor/RoadPreviewTests.cs`

**受け渡し:**

- 出す: `RoadNetworkComponent.ShowPreview(RoadNetwork edited, IReadOnlyCollection<int> changedRoadIds)`。`edited` の中の変わった道路だけを仮に表示し、同じ番号の本物の表示を隠す。続けて呼ぶと、前の仮の表示と入れ替える
- 出す: `RoadNetworkComponent.EndPreview()`。仮の表示を消し、隠した表示を戻す。仮の表示がなければ何もしない
- 出す: `RoadNetworkComponent.Index`（`RoadIndex`）。変わった道路だけを `Refresh` し、`RebuildAll` のあとは新しく作る
- 出す: `static bool RoadNetworkComponent.IsRoad(Collider collider)`。道路の当たり判定か。`RoadView` は `internal` で、エディタ用のアセンブリから見えないため

決まり:

- 仮の表示は、いちばん細かい形だけを作り、当たり判定を付けない。マウスを動かすたびに作り直すため。
- 保存するデータ（`Network`）は変えず、シーンに未保存の印も付けない。
- `Edit`、`Rebuild`、`RebuildAll`、`OnDisable` は、先に `EndPreview` を呼ぶ。隠したままの道路を残さないため。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// TwoRoads を表示し、1本目を延ばした写しで ShowPreview → 見えている MeshRenderer の範囲が延びる
//   Network は元のまま、シーンの isDirty は false、2本目の部品は同じ Transform
// 仮の表示には MeshCollider がない。1本目の本物の当たり判定も、その間は無効
// EndPreview → 見える部品とメッシュの数が、ShowPreview の前と同じ
// ShowPreview を30回続ける → メッシュの数が増え続けない
// ShowPreview のあとに RebuildAll、または enabled = false → 仮の表示が残らない
// Index: AddRoad のあとに Index.Shape(新しい番号) が取れる。種類を変えると、HalfWidth が新しい幅になる
// IsRoad: 道路の MeshCollider は true、ほかの BoxCollider は false
// 1 km、角10個の道路の ShowPreview が、2回目以降は20 ms以内
```

- [ ] **手順2: 失敗を確かめる** Unityのテスト → `ShowPreview` がないという `error CS`
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** Unityのテスト → 失敗0
- [ ] **手順5: コミット** `決める前のできあがりを仮に表示する`

---

### Task 8: 引く操作

**ファイル:**

- 作成: `Pkg/Editor/Drawing/RoadDrawingTool.cs`、`RoadDraftObject.cs`、`RoadDrawingSettings.cs`、`SceneAim.cs`
- 変更: `Pkg/Editor/RoadNetworkComponentEditor.cs`
- テスト: `Pkg/Tests/Editor/RoadDrawingToolTests.cs`、`SceneInput.cs`（テスト用に、`SceneView.SendEvent` で入力を送る道具）

**受け渡し:**

- 使う: `RoadSnapper.Snap`、`RoadDrawing.Preview`、`RoadDrawing.Commit`、`ShowPreview`、`EndPreview`、`Index`
- 出す: `[EditorTool("道路を引く", typeof(RoadNetworkComponent))] sealed class RoadDrawingTool : EditorTool`。`CanEdit` が false なら `IsAvailable` も false
- 出す: `sealed class RoadDraftObject : ScriptableObject { RoadDraft Draft }`。`HideFlags.HideAndDontSave`。Ctrl+Zの記録に入れるための入れ物
- 出す: `sealed class RoadDrawingSettings : ScriptableSingleton<RoadDrawingSettings> { string TypeId = "city-two-lane"; double HeightOffset; bool IsParallel; double ParallelGap }`
- 出す: `static class SceneAim`。マウスの位置から、道路網のローカル座標の `Ray3`、`Ground`、`Reach` を求める
- 出す: 設定画面（Inspector）のいちばん上に「道路を引く」ボタン。押すとこの道具に切り替える

操作の決まり:

| 入力 | 動き |
|---|---|
| 左を押して離す | 離した所に点を置く |
| 点がないときに、左を押して5画素より動かしてから離す | 押した所と離した所に点を置く |
| ダブルクリック、最後の点から5画素以内での左クリック | 置いた所まで作って終わる |
| 右を動かさずに離す | 点があれば、置いた所まで作って終わる。なければ何もせず、標準のメニューに任せる |
| Enter（テンキーも） | 点があれば、置いた所まで作って終わる |
| Esc | 点があれば、引いている道路をやめる。なければ標準の動きに任せる |
| Shift | 押している間、吸い付きを止める。押した瞬間と離した瞬間にも表示を直す |
| PageUp、PageDown | 高さを1 mずつ変える。Shiftで5 m。引いていないときも効く |
| Delete、Ctrl+X | 受け取って何もせず、「道路を引いている間は、道路網を消せません」と画面に出す |

- 置いた点が1つだけで終わったら、道路は作らずにやめる。
- 高さの上げ下げは、引き終わっても残す。高架を続けて引くときに、毎回やり直さなくて済むようにするため。（提案）
- Altを押しているとき、`Tools.viewToolActive` のとき、`GUIUtility.hotControl` が自分以外のときは、マウスに触らない。
- 地面の高さは、道路網のあるシーンの `PhysicsScene` で調べ、`RoadNetworkComponent.IsRoad` の当たり判定は飛ばす。何にも当たらなければ、道路網のローカルの高さ0の面を使う。その面にも当たらない向き（空を見ている）では、点を置かず、仮の表示も出さない。
- 引き終わり: `EndPreview` → `Undo.ClearUndo(入れ物)` → 点を空にする → `Undo.IncrementCurrentGroup` → `Undo.RecordObject(道路網, "道路を引く")` → `Edit`。
- やめる、道具を替える、選択を変える、道路網が消える、スクリプトを読み込み直す: `EndPreview` → `Undo.ClearUndo(入れ物)` → 点を空にする。
- Ctrl+Zとやり直し（`Undo.undoRedoPerformed`）のあとは、仮の表示を作り直す。

- [ ] **手順1: 失敗するテストを書く**

`SceneInput` は、Sceneの窓を開いて真上から見る形にし、`WorldToScreenPoint` で求めた画面の位置に入力を送る。

```csharp
// 3回クリックして右クリック → 道路1本、角1つ。端の位置は狙った位置と0.01 m以内。入れ物の点は空
// 3回クリック → Undo.PerformUndo → 点は2つ、道路は0本。PerformRedo → 点は3つ
// 引き終わったあと Undo.PerformUndo 1回 → 道路は0本。PerformRedo 1回 → 道路が戻る
// 2点を置く → 別のオブジェクトを Undo に入れて動かす → Esc → 点は空で、動かしたオブジェクトはそのまま。
//   Undo.PerformUndo 1回 → 動かしたオブジェクトが戻る
// Enter、ダブルクリックでも、右クリックと同じ結果
// 1点だけで右クリック → 道路は0本、点は空。Undo.PerformUndo で点が戻らない
// 右を押して40画素動かして離す → 点はそのまま、道路は0本
// 点がないとき、押して引きずって離す → 点は2つ
// Shiftを押しながら、道路の端のすぐ横をクリック → 吸い付かない。押さなければ、端と同じ点を使う
// PageUp を2回 → 次の点の高さは2 m。Shift + PageDown → −3 m
// SoftDelete、Delete、Cut のコマンド → 道路網のオブジェクトが残る
// 2点を置いてから、選択を外す / 道具を替える / DestroyImmediate(道路網) → 例外なし、仮の表示とメッシュが残らない
// 位置 (100, 10, 50)、Y回転30度の道路網 → 引いた端のワールド座標が、狙った位置と0.01 m以内
// BoxCollider の地面（上の面が高さ3 m）→ 点の高さは3 m。道路の当たり判定の上でも、地面の高さを使う
// CanEdit が false → IsAvailable は false
```

- [ ] **手順2: 失敗を確かめる** Unityのテスト → `RoadDrawingTool` がないという `error CS`
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** Unityのテスト → 失敗0
- [ ] **手順5: コミット** `編集画面で道路を引く道具を追加`

---

### Task 9: 案内の表示と、道具の欄

**ファイル:**

- 作成: `Pkg/Editor/Drawing/RoadDrawingOverlay.cs`、`DrawingText.cs`、`DrawingGuides.cs`
- 変更: `RoadDrawingTool.cs`、`UnityProject/Assets/Tools/Editor/ScenePhotographer.cs`
- テスト: `Pkg/Tests/Editor/DrawingTextTests.cs`

**受け渡し:**

- 出す: `static class DrawingText`。`string SnapName(SnapResult snap)`、`string Label(DrawingPreview preview, double heightOffset)`、`string Warning(RoadWarning warning)`
- 出す: `[Overlay(typeof(SceneView), "道路を引く")] sealed class RoadDrawingOverlay : Overlay, ITransientOverlay`。この道具を使っている間だけ見える
- 出す: `static class DrawingGuides`。案内線、置いた点、マウスの横の文字、警告の印を描く

文字の決まり:

| 場面 | 文 |
|---|---|
| 吸い付きの名前 | 道路の端、道路の途中、道路に直角、まっすぐ、直角、45度、近くの道路と平行、近くの道路に直角、延長線、前と同じ長さ、X方向、Z方向。2つなら「まっすぐ と 前と同じ長さ」 |
| 長さ、角度、半径、勾配 | `45.0 m`、`左 30°` か `右 30°`、`半径 25.0 m`、`上り 3.0 %` か `下り 3.0 %`。角度は1度未満、半径は無限大、勾配は0.1 %未満なら出さない |
| 高さの上げ下げ | `高さ +2 m`。0なら出さない |
| 警告 | `半径 12.0 m は目安の 50 m より小さい`、`勾配 9.0 % は目安の 7 % より急`、`道路の幅に合わせて半径を広げた`、`直線が足りず半径を縮めた`、`カーブの内側がとがっている`、`ほぼ真後ろへ折り返している` |

道具の欄に並べるもの: 道路の種類（`Types` の一覧から名前で選ぶ）、高さの上げ下げ、「2本同時」の入り切り、間隔、「反対側に作る」（間隔の正負を入れ替える）、操作の短い説明。`ParallelGap` が0のうちは、種類の全体の幅 + 2 m を使い、種類を替えると一緒に変わる。数字を入れたら、その値に固定する。（提案）選んでいた種類が一覧から消えたら、一覧の先頭に替える。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// SnapKind のすべての値（None を除く）に名前がある。RoadWarningKind のすべての値に文がある
// Label: 長さ45、左30度、半径25、勾配0.03、高さ2 → 表の5つの文がこの順で入る
// Label: 長さ45だけ → 「45.0 m」だけ。角度、半径、勾配、高さは出ない
// 欄の種類の選択肢 → 道路網の Types の名前と同じ並び。null の欄があっても例外なし
// 選んでいた種類を一覧から消す → 先頭の種類になる
// ParallelGap が0 → 街の2車線の全体の幅 + 2。30を入れてから種類を替える → 30のまま
```

- [ ] **手順2: 失敗を確かめる** Unityのテスト → `DrawingText` がないという `error CS`
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** Unityのテスト → 失敗0
- [ ] **手順5: 写真で確かめる**

  `ScenePhotographer` に、引いている途中の2枚を足す（保存はしない）。`7-drawing.png` は、カーブを含む4点の仮の表示。`8-parallel.png` は、2本同時の平行。仮の表示が本物と同じ見た目か、平行の間隔がカーブでも同じかを見る。案内線と文字は `OnToolGUI` で描くので写らない。ユーザーの確認に回す。

- [ ] **手順6: コミット** `引いている間の長さ、角度、警告と、道具の欄を追加`

---

### Task 10: 仕上げ

**ファイル:** `docs/claude/progress.md`、`CLAUDE.md`、`docs/claude/specs/2026-12-24-hand-drawn-road-design.md`

- [ ] **手順1: 全部を確かめる** `dotnet test`、Unityのテスト、`bash tools/check-meta.sh` → すべて成功
- [ ] **手順2: 資料を直す** `progress.md` に、道具の使い方、仮の表示の決まり、次の計画（引いたあとに直す）を書く。設計書の「作る順番」に、3つ目を2つのPRに分けたことを書く。`CLAUDE.md` は100行以内に収める
- [ ] **手順3: コミット** `道路を引く道具の資料を更新`
- [ ] **手順4: 全体をレビューする** 別のレビュー役が1回。重大なものと直したほうがよいものは、再現するテストを書いてから直す
- [ ] **手順5: PRを作る** ユーザーに、次の5つの確認を頼む

  1. 右クリックで引き終わり、右のドラッグで視点が動くこと。
  2. Ctrl+Zで1点ずつ戻り、引き終わったあとは1本ずつ戻ること。
  3. 吸い付きが強すぎたり、弱すぎたりしないこと。
  4. 引いている途中の表示が、もたつかずに付いてくること。
  5. 案内線、文字、道具の欄が見やすいこと。
