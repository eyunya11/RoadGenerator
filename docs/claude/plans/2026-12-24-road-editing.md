# 引いた道路を直す道具 実装計画

> **実行するエージェントへ:** superpowers:subagent-driven-development または superpowers:executing-plans を使い、タスクごとに進める。進み具合は、各手順のチェックボックス（`- [ ]`）に記録する。

**目標:** 引いた道路を、Sceneでつかんで直せるようにする。まとめて選ぶ、右クリックのメニュー、Delete、高さの微調整、カーブの制御点まで入れる。

**仕組み:** 今の「道路を引く」道具に足し、道具の切り替えはなくす。直す計算はCoreに置く。つかんでいる間は、本物のデータを変えずに、つかむ前の写しから毎回計算し直して仮の表示で見せる。離したときに、同じ計算を本物に1回だけ行う。

**使うもの:** Unity 6000.3.16f1（`EditorTool`、`Overlay`、`GenericMenu`、`Undo`）、Unity Test Framework、C# 9.0

**設計書:** [2026-12-24-hand-drawn-road-design.md](../specs/2026-12-24-hand-drawn-road-design.md)。この計画は「作る順番」の3つ目「引く道具」の後半を扱う。

**ここで作らないもの:** 道路を分ける、つなぐなどの「まとめて整える機能」（T1、T3、T4、T5、T6、T10）。種類を作る画面。平行な2本の続きを、向きを変えて引いたときの継ぎ目。

## 全体の制約

- 名前空間とアセンブリ名は `RoadGenerator.Core`、`RoadGenerator.UnityRuntime`、`RoadGenerator.UnityEditorTools`。1ファイル1型、ファイル名は型名と同じ。privateフィールドは `_camelCase`。
- 置き場所は `Packages/com.eyunya11.roadgenerator/`（以下 `Pkg/`）。Coreのテストは `tests/RoadGenerator.Core.Tests/`、Unityのテストは `Pkg/Tests/Editor/`。
- Coreは .NET Standard 2.1 と C# 9.0。`UnityEngine` とNuGetパッケージに依存させない。`record` と `init` は使わない。
- 長さはメートル、角度はラジアン、座標は倍精度。Yが上の左手系。Coreに渡す位置は、道路網から見た位置（ローカル座標）にする。
- 画面の文は日本語。CS2やMODの文章、画像、コードは使わない。見本（`.superpowers/prototype/`）のコードも写さない。
- ブランチは `feature/road-editing`。git worktreeは使わない。コミットメッセージは日本語。
- Unityのテストは、CLAUDE.mdのEditModeのコマンドをGit Bashから実行する。**先に、エディタで `UnityProject` を開いていないことを確かめる。開いていたら、閉じてもらう。勝手に終了させない。** 結果は `UnityProject/Logs/test-results.xml`（失敗0）と `test.log`（`error CS` なし）で見る。以下「Unityのテスト」と書く。
- ファイルを足したタスクでは、Unityのテストのあとにできた `.meta` も同じコミットに入れ、`bash tools/check-meta.sh` の終了コード0を確かめる。

## 操作の決まり

点を1つも置いていないとき（引いていないとき）の動き。引いている途中は、今までと同じ。

| 入力 | 動き |
|---|---|
| 道路の上で左を押し、5画素より動かす | つかんで動かす。何をつかんだかは次の表 |
| 道路の上で左クリック | 今までどおり、そこから引き始める。ただし、途中の角の点の上では、その角を選ぶ |
| 何もない所で左クリック、左ドラッグ | 今までどおり、引き始める |
| Shiftを押しながら、道路の上で左クリック | 近くに点があればその点、なければ道路を、選んでいるものに足す。選んであれば外す（提案）。道路の外なら、端のすぐ横でも、今までどおり吸い付かずに引き始める |
| Shiftを押しながら左ドラッグ | 四角で囲んで、選んでいるものに足す（提案） |
| 道路の上で右クリック | メニューを出す。右ドラッグは、今までどおり視点を動かす |
| Delete | 選んだ道路と角を消す。選んでいなければ「消す道路や角を選んでください」と出す。道路網のオブジェクトは消さない |
| PageUp、PageDown | 点か道路を選んでいれば、その高さを0.1 m変える。Shiftで1 m、Ctrlで0.01 m。1回押すごとに1回の操作とする。選んでいなければ、今までどおり次に引く高さを変える |
| Esc | つかんでいれば、つかむ前に戻す。次に、選んでいるものを外す。どちらもなければ標準の動きに任せる |

| つかんだ所 | 動かしたときの変化 |
|---|---|
| 角 | 角が動く |
| 端 | 端が動き、つながる道路も付いてくる（M2）。ほかの道路の端や途中で離すと、つながる |
| まっすぐな所 | 角が1つ増え、そこから曲がる（M3） |
| カーブ | 半径が変わる。最大の97 %以上まで広げると「いつも最大」に戻る |
| 選んだものの1つ（2つ以上選んでいるとき） | 選んだものが、まとめて動く |
| 細かく直しているカーブの4つの制御点 | カーブの始まり、終わり、曲がり方が変わる（M4） |

- つかんでいる間のShiftは、吸い付きと数字の丸めを止める。Ctrlは、動く量を8分の1にし、吸い付きと丸めも止める（M7）。吸い付いたままだと、細かく動かせないため。
- つかんで動かしても、高さは変えない。例外は、端をほかの道路につないだとき（相手の高さに合わせる）と、道路の途中に付いた端を動かしたとき（付いている道路の高さに従う）。（提案）
- 引き終わった道路は、自動では選ばない。選ぶと、高架を続けて引くときのPageUpが、引いた道路の高さを変えてしまうため。
- つかんで動かしたものは、選んだ状態にする。引き始めたら、選んでいるものを外す。
- 何を選んでいるかは、Ctrl+Zの記録に入れない。

今の動きから変わるのは、次の4つ。

- 道路の上から押して引きずると、枝道ではなく「つかむ」になる。枝道はクリックで引き始める。
- 途中の角の上をクリックすると、枝道ではなく、その角を選ぶ。
- Shiftを押しながら道路の上をクリックすると、引き始めずに選ぶ。
- Shiftを押しながら引きずると、引き始めずに囲む。

## 先に試して分かったこと（2026-12-24）

Coreは今のコードで、入力は一時的なUnityプロジェクトの `SceneView.SendEvent` で確かめた。実際のマウスでは試していない。

- **まとめて動かす:** 枝道の付いた道路の点を `MoveNode` と `MoveCorner` で1つずつ20 m動かすと、枝道の付け根は10 mしか動かなかった。全部の点を動かしてから `RoadPropagation` を1回だけ動かすと、正しく20 m動いた。まとめて動かす操作をCoreに足す。
- **端を重ねる:** `MoveNode` で端を別の道路の端へ重ねても、つながらなかった（点は4つのまま）。つなぐ操作をCoreに足す。
- **一直線の角を細かく直す:** `FreeCorner.Begin` で4つの長さが0になり、そのあと曲げると半径が0.01 mになった。
- **つかんでいる間のキー:** Ctrlは、押した瞬間、離した瞬間、`MouseDrag` のどれでも分かった。Escも `KeyDown` として届いた。
- **つかんでいる間のCtrl+Z:** 道具も `hotControl` も残り、次の `MouseDrag` も届いた。つかむのをやめる処理を、道具の側で行う。
- **PageUp:** Shift、Ctrlと一緒でも `KeyDown` として届いた。

## 見落としやすい点

どれも、担当するタスクの手順にテストを入れてある。

1. つかんでいる間のCtrl+Z: つかむのをやめ、仮の表示も残さない（タスク5）。
2. 枝道の付いた道路をまとめて動かす: 枝道の付け根と場所ごとの変更が、同じだけ動く（タスク1）。
3. 高架と下の道路が重なる所: 見えているほうをつかむ。高架の点を動かしても、地面の高さに落ちない（タスク2、5）。
4. 選んだあとに、Ctrl+Zや設定画面で道路が変わる: 無くなった道路や、番号のずれた角を選んだままにしない（タスク2、6）。
5. 端だけを選んでDelete、何も選ばずにDelete: 道路も、道路網のオブジェクトも消えない（タスク6）。

---

### Task 1: まとめて動かす、端をつなぐ（Core）

**ファイル:**

- 作成: `Pkg/Runtime/Core/Network/RoadPointId.cs`
- 変更: `Pkg/Runtime/Core/Network/RoadNetworkEditor.cs`、`Pkg/Runtime/Core/Shape/FreeCorner.cs`
- テスト: `RoadNetworkEditorTests.cs`、`FreeCornerTests.cs`

**受け渡し:**

- 出す: `readonly struct RoadPointId : IEquatable<RoadPointId>`。`int NodeId`、`int RoadId`、`int CornerIndex`、`bool IsNode`、`static Node(int nodeId)`、`static Corner(int roadId, int index)`。端は、共有する道路が何本でも1つの点とする
- 出す: `EditResult MovePoints(IReadOnlyCollection<RoadPointId> points, Vec3 offset)`
  - 全部の点を動かしてから、`RoadPropagation` を1回だけ動かす
  - 道路の途中に付いた端は、付いている道路も形が変わるなら `RoadPropagation` に任せる。変わらないなら `MoveNode` と同じく、道路に沿って動かす
  - 1本でも短すぎる道路ができるなら `TooShort`、点が1つでもなければ `NotFound` で、何も変えない
- 出す: `EditResult JoinEnd(int nodeId)`。同じ場所（1 cm以内、高さも含む）にある別の点か、ほかの道路の途中へつなぐ。同じ種類の2本だけになったら `AddRoad` と同じ決まりで1本にまとめ、`RoadId` に残った道路を入れる。つなぐ相手がないか、すでに道路の途中に付いているなら、何も変えずに成功を返す
- 変える: `FreeCorner.Begin` は、カーブの長さが0の角では何もせず、`bool` で始めたかを返す

- [ ] **手順1: 失敗するテストを書く**

```csharp
// 道路 (0,0,0) (100,0,0) (120,0,20) と、(30,0,0) から出る枝道。道路の3点を (20,0,0) 動かす
//   → 枝道の付け根は (50,0,0)、OnRoadDistance は 30 のまま。枝道の反対の端は動かない
// 同じ道路に、距離10〜20の場所ごとの変更 → 範囲は10〜20のまま
// 共有する端を1つだけ動かす → 使っている2本とも ChangedRoadIds に入る
// 枝道の付け根だけを (5,0,3) 動かす → 道路に沿って (35,0,0)。高さだけ (0,1,0) 動かす → 位置は変わらない
// 2点の道路の片方だけを、もう片方の0.1 m以内へ動かす → TooShort、道路網はJSONで同じ
// 無い番号の角、NaN の offset → NotFound、NotFinite。どちらも道路網は同じ
// 端を、同じ種類の道路の端へ動かして JoinEnd → 道路1本、点3つ（端2、角1）。種類が違えば道路2本で、点を共有
// 端を、ほかの道路の途中へ動かして JoinEnd → OnRoadId がその道路
// 自分の反対側の端へ動かして JoinEnd → StartNodeId と EndNodeId が同じ（輪）
// 高さが1 m違う端の真上で JoinEnd → つながらず、成功
// 一直線の角で Begin → false、Mode は元のまま。30度の角 → true、できる形は元の円弧と 0.01 m 以内
```

- [ ] **手順2: 失敗を確かめる** `dotnet test` → `MovePoints` がないというコンパイルエラー
- [ ] **手順3: 書く** `MoveNode` は、中身を `MovePoints` と共有させる。今のテストは変えない
- [ ] **手順4: 成功を確かめる** `dotnet test` → 失敗0
- [ ] **手順5: コミット** `点をまとめて動かす操作と、端をつなぐ操作を追加`

---

### Task 2: 選んだものと、つかめる所（Core）

**ファイル:**

- 作成: `Pkg/Runtime/Core/Editing/RoadSelection.cs`、`RoadGrip.cs`、`GripKind.cs`、`RoadGripFinder.cs`
- テスト: `RoadSelectionTests.cs`、`RoadGripFinderTests.cs`

**受け渡し:**

- 使う: `RoadPointId`、`RoadIndex`、`SnapQuery`（`Ray` と `ReachAt` だけ）
- 出す: `sealed class RoadSelection`
  - `IReadOnlyCollection<int> RoadIds`、`IReadOnlyCollection<RoadPointId> Points`（1つずつ選んだ点）、`bool IsEmpty`、`int Count`（道路と点の合計）
  - `Clear()`、`Select(RoadNetwork, RoadPointId)`、`SelectRoad(RoadNetwork, int)`（どちらも、ほかを外して1つだけにする）、`Toggle(RoadNetwork, RoadPointId)`、`ToggleRoad(RoadNetwork, int)`
  - `AddInside(RoadNetwork network, Func<Vec3, bool> isInside)`: 中にある端と角を足す。端と角がすべて中にある道路は、道路ごと選ぶ
  - `KeepType(RoadNetwork network, string typeId)`: その種類の道路と、その点だけを残す
  - `Prune(RoadNetwork network)`: 無くなった道路と点を外す。選んだときと角の数が違う道路では、角をすべて外す
  - `IReadOnlyCollection<RoadPointId> AllPoints(RoadNetwork network)`: 選んだ点と、選んだ道路のすべての点。重なりなし
  - `bool Contains(RoadGrip grip)`: つかんだ点か、つかんだ道路が選ばれているか
- 出す: `enum GripKind { End, Corner, Line, Curve, FreeStart, FreeStartHandle, FreeEndHandle, FreeEnd }`
- 出す: `sealed class RoadGrip { GripKind Kind; int RoadId; RoadPointId Point; int CornerIndex; Vec3 Position }`。`Line` の `CornerIndex` は、角を足す番号。`Curve` と `Free…` の `Point` は、その角
- 出す: `static class RoadGripFinder`。`RoadGrip Find(RoadIndex index, SnapQuery aim, RoadSelection selection)`（なければ null）、`IReadOnlyList<RoadGrip> GripsOf(RoadIndex index, int roadId, RoadSelection selection)`（印を描くための、点と制御点）

探す順番。光線からの離れで測り、同じ順位なら近いもの、離れも同じなら手前のものにする。マウスが載っている道路より2 m以上低い点は、隠れているので選ばない（`RoadSnapper` の端と同じ決まり）。

| 順位 | 相手 | 届く範囲 |
|---|---|---|
| 0 | 1つだけ選んだ、細かく直している角の4つの制御点 | `Reach` × 1.3 |
| 1 | 端と角 | `Reach` × 1.3 |
| 2 | 道路の面。いちばん近い中心線の上が、カーブなら `Curve`、ほかは `Line` | 道路の上 |

細かく直している角のカーブをつかんだときは、`Corner` を返す（半径では決まらないため）。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// 道路 (0,0,0) (50,0,0) (50,0,50)、真上から、Reach = 1
// (0.5,0,0.5) → End、NodeId は始点。(50,0,0) の角の近く → Corner、CornerIndex 0
// (20,0,1) → Line、CornerIndex 0、Position は (20,0,0)。(50,0,45) → Line、CornerIndex 1
// カーブの真ん中 → Curve、CornerIndex 0。道路の外 → null
// 高さ6 mの道路の下に端 → 真上からは高架の Line。横からのぞくと、下の端の End
// 角を Free にして選ぶ → 4つの位置で FreeStart、FreeStartHandle、FreeEndHandle、FreeEnd。
//   選んでいない、またはほかの点も選んでいる → 制御点は見つからず、GripsOf にも入らない
//   Free のカーブの上 → Corner
// Toggle を2回 → 空。ToggleRoad で道路を選び、その点も Toggle → AllPoints に重なりがない
// AddInside: 角だけを囲む → 点1つ。3点とも囲む → RoadIds にその道路、Points は空
// KeepType: 2種類の道路と、2本が共有する端を選ぶ → 残した種類の道路と、その端だけ
// Prune: 道路を消す、別の角を1つ消す → 無い道路と、番号のずれる角が外れる。端の選択は残る
```

- [ ] **手順2: 失敗を確かめる** `dotnet test` → `RoadSelection` がないというコンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** `dotnet test` → 失敗0
- [ ] **手順5: コミット** `道路と点を選ぶ仕組みと、つかめる所を探す計算を追加`

---

### Task 3: つかんだものを動かす計算（Core）

**ファイル:**

- 作成: `Pkg/Runtime/Core/Editing/RoadEditing.cs`、`EditPreview.cs`
- テスト: `RoadEditingTests.cs`

**受け渡し:**

- 使う: `MovePoints`、`JoinEnd`、`RoadGrip`、`RoadSelection`
- 出す: `static class RoadEditing`。どれも `RoadNetworkEditor` に対する1つの操作で、仮の表示と本番の両方で使う
  - `EditResult Drag(RoadNetworkEditor editor, RoadGrip grip, RoadSelection selection, Vec3 to, bool isFine)`
  - `EditResult Lift(RoadNetworkEditor editor, RoadSelection selection, double height)`
  - `EditResult Delete(RoadNetworkEditor editor, RoadSelection selection)`: 選んだ道路と角を消す。端だけなら何も消さずに `NotFound`
  - `EditPreview Preview(RoadNetwork network, IRoadTypeSource types, Func<RoadNetworkEditor, EditResult> edit)`: 写しに操作し、元は変えない
- 出す: `sealed class EditPreview { RoadNetwork Network; IReadOnlyCollection<int> ChangedRoadIds; EditError Error; int RoadId; IReadOnlyList<PlacedWarning> Warnings }`。失敗なら、`Network` は元と同じ中身、`ChangedRoadIds` は空。警告を集める処理は `RoadDrawing.Preview` と共有する

動かし方の決まり:

- `to` は、つかんだ所の行き先。動く量は `to - grip.Position`。選んだものが2つ以上あり、つかんだものがその中にあれば、`AllPoints` を同じ量だけ動かす。このときは、つないだり、角を消したりしない。
- 端: 動かしてから `JoinEnd`。
- 角とまっすぐな所: 動かした結果、曲がる角度が0.5度未満で、高さも前後を結ぶ線から1 cm以内なら、その角を消す。まっすぐに戻したときに、要らない角を残さないため。
- カーブ: 角からカーブの真ん中までの長さを `E`、曲がる角度を `θ` とすると、半径は `E / (1 / cos(θ/2) - 1)`。`E` は、つかんだときの長さに、角の二等分線に沿った動きを足したもの。100 m未満は1 m、それ以上は5 m刻みに丸める（`isFine` なら0.1 m）。`SmallestRadius` より小さくしない。`LargestRadius` の97 %以上なら `Largest` にする。
- 制御点: 角と前後の点を結ぶ直線の上だけを動く。`StartLength` と `EndLength` は0.5 m以上、その区間の長さ以下。制御点は、カーブの長さの9割か、円弧と同じ位置の遠いほうまで（`PlanSolver` と同じ上限）。カーブの長さを変えると、制御点は同じ割合で付いてくる。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// 道路 (0,0,0) (50,0,0) (50,0,50)
// Line (20,0,0) を (20,0,10) へ → 角2つ、足した角は番号0で Largest。(20,0,0.05) へ → 角は1つのまま
// 角 (50,0,0) を (25,0,25) へ → 角が消えて、まっすぐな1本
//   同じ動きで、角の高さだけ2 m → 角は残る
// 端 (50,0,50) を別の道路の端へ → 1本にまとまり、RoadId は残った道路
// カーブを内側へ、半径がちょうど20.4 mになる所まで → Fixed、20。isFine なら 20.4
//   角へ近づけすぎる → SmallestRadius。外へ広げ、最大の98 % → Largest
// 道路全部と、離れた別の道路の角1つを選んで (10,0,0) → 全部が10 m動き、角の数は同じ
// Free の角: FreeStart を角から遠ざける → StartLength が伸び、StartHandle の割合は同じ
//   FreeStartHandle を端より外へ → StartLength の9割で止まる（30度の角）
// Lift 0.1: 途中に付いた端だけ → 高さは変わらない。ほかの点 → 0.1 m上がる
// Delete: 角2つと別の道路 → 角2つが消え、道路が消える。大きい番号から消しても小さい番号から消しても同じ
//   端だけ → NotFound で、道路網は同じ
// Preview: 元の道路網はJSONで同じ。TooShort のとき ChangedRoadIds は空
// Preview と、同じ操作を本物に行った結果 → JSONで同じ
```

- [ ] **手順2: 失敗を確かめる** `dotnet test` → `RoadEditing` がないというコンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** `dotnet test` → 失敗0
- [ ] **手順5: コミット** `つかんだ角、端、カーブを動かす計算を追加`

---

### Task 4: 動かす間の吸い付きと、輪を閉じる吸い付き（Core）

**ファイル:**

- 変更: `Pkg/Runtime/Core/Drawing/RoadSnapper.cs`、`SnapQuery.cs`、`SnapKind.cs`
- テスト: `RoadSnapperTests.cs`

**受け渡し:**

- 出す: `SnapKind.Original`（元の向き）
- 出す: `SnapQuery.IgnoredRoadIds`（`IReadOnlyCollection<int>`、最初は空）。端、途中、平行、延長線の相手から外す
- 出す: `SnapResult RoadSnapper.SnapDragged(RoadIndex index, SnapQuery query, RoadGrip grip)`。`End`、`Corner`、`Line` で使う
- 変える: 引く途中で点を3つ以上置いていれば、最初の点を `RoadEnd` の候補に足す（一筆で輪を閉じるため）。`RoadId` は0

`SnapDragged` の決まり:

- 案内線は、隣の点（端なら1つ、角なら前後の2つ、まっすぐな所ならその区間の両端）から出す。順番は、つかむ前の自分へ向かう線（`Original`）、隣の区間の向き（まっすぐ、直角）、近い道路に平行と直角、45度。
- 端だけは、ほかの道路の端と途中にも吸い付く。角は、道路には吸い付かない。
- 端は、隣の点からの長さを1 m刻みにする。角は、案内線の上でだけ1 m刻みにする。
- 自分の道路と、自分に付いている道路は、呼ぶ側が `IgnoredRoadIds` に入れる。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// 道路 (0,0,0) (50,0,0) (50,0,50)、Reach = 1、自分は IgnoredRoadIds
// Line (20,0,0) をつかみ、狙い (30, 0.6) → Original、Z は 0
// 角 (50,0,0) をつかみ、狙い (60.4, 0.5) → Original か Straight、位置は (60,0,0)
// 端 (50,0,50) をつかみ、狙い (50.5, 70.3) → Original、(50,0,70)
// 端をつかみ、別の道路の端の0.8 m横 → RoadEnd、位置は端ちょうど。角では RoadEnd にならない
// 端をつかみ、自分の元の位置の0.5 m横 → 自分の端には吸い付かない
// 端をつかみ、自分の反対側の端の近く → RoadEnd（輪にできる）。IgnoredRoadIds でも、この端だけは候補にする
// Off に Original → 使わない。IsFree → 吸い付かない
// 引く途中: 4点目の狙いが、最初の点の0.8 m横 → RoadEnd、最初の点ちょうど。2点しか置いていなければ、ならない
// その4点目で RoadDrawing.Commit → 道路1本、StartNodeId と EndNodeId が同じ
```

- [ ] **手順2: 失敗を確かめる** `dotnet test` → `SnapDragged` がないというコンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** `dotnet test` → 失敗0
- [ ] **手順5: コミット** `つかんで動かす間の吸い付きと、輪を閉じる吸い付きを追加`

---

### Task 5: つかんで動かす操作

**ファイル:**

- 作成: `Pkg/Editor/Editing/RoadGrabber.cs`
- 変更: `Pkg/Editor/Drawing/RoadDrawingTool.cs`、`SceneAim.cs`、`Pkg/Runtime/Unity/RoadNetworkComponent.cs`（必要なときだけ）
- テスト: `Pkg/Tests/Editor/RoadGrabTests.cs`、`SceneInput.cs`、`RoadPreviewTests.cs`

**受け渡し:**

- 使う: `RoadGripFinder.Find`、`RoadSnapper.SnapDragged`、`RoadEditing.Drag` と `Preview`、`ShowPreview`、`EndPreview`
- 出す: `internal sealed class RoadGrabber`。`Begin(RoadGrip grip, Vector2 mouse)`、`Move(Vector2 mouse, bool isFree, bool isSlow)`、`Drop()`、`Cancel()`、`RoadGrip Grip`、`EditPreview Preview`、`SnapResult Snap`
- 出す: `RoadDrawingTool` の `RoadSelection Selection`、`RoadGrip Hover`（マウスの下のつかめる所）、`internal bool Commit(string undoName, Func<RoadNetworkEditor, EditResult> edit)`
- 出す: `SceneAim.ReadAt(RoadNetworkComponent component, Vector2 mouse, double height)`。地面の代わりに、道路網のローカルの高さ `height` の面を使う

決まり:

- つかんだ所の画面での位置から始め、マウスの動きを足していく。Ctrlを押している間は、動きの8分の1を足す。`SceneAim` には、この位置を渡す。つかんだ瞬間に点がマウスへ飛ばず、Ctrlを離しても位置がずれない。
- `Commit`: `Undo.IncrementCurrentGroup` → `Undo.RecordObject(道路網, 名前)` → `Edit` → `PrefabUtility.RecordPrefabInstancePropertyModifications` → `Undo.FlushUndoRecordObjects` → `Undo.IncrementCurrentGroup`。引き終わりもこれを使う。`Edit` は途中の失敗を戻さないので、先に `RoadEditing.Preview` で成功を確かめる。失敗なら記録も変更もせず、理由を画面に出す。
- 離したときに位置が変わっていなければ、何も記録しない。
- つかむのをやめる場面: Esc、Ctrl+Zとやり直し、道具か選択を替える、道路網が消える、`CanEdit` が false になる。どれも `hotControl` を放し、`EndPreview` を呼ぶ。
- Ctrl+Zの名前は「角を動かす」「端を動かす」「道路を曲げる」「半径を変える」「まとめて動かす」「カーブを細かく直す」。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// 角を押して30画素動かして離す → 角の位置が、離した所と0.01 m以内（Shiftで吸い付きなし）。引く点は0
//   Undo.PerformUndo 1回で元の位置、PerformRedo 1回で動かした位置
// 動かしている途中 → Network はJSONで元のまま、仮の表示がある。離したあと、仮の表示はない
// まっすぐな所 → 角が増える。カーブ → 半径が変わる。共有する端 → 2本とも付いてくる
// 道路の上を4画素だけ動かして離す → つかまず、引く点が1つ置かれる
// Ctrlを押しながら80画素 → 10画素分だけ動く。途中でCtrlを離しても、点は飛ばない
// つかんでいる途中に Esc / Undo.PerformUndo / 道具を替える / 選択を外す / DestroyImmediate(道路網)
//   → 例外なし、hotControl は0、仮の表示とメッシュが残らない、つかんだ道路は動かない
// 高さ6 mの高架の角を、斜め上から動かす → Y は6のまま。地面に BoxCollider があっても同じ
// 端を別の道路の端で離す → 1本になり、Undo 1回で2本に戻る
// 短くなりすぎる所で離す → 道路網は元のまま、Ctrl+Zの記録も増えない
// 位置 (100,10,50)、Y回転30度の道路網でも、角がマウスの下へ動く
// 1 km、角10個の道路と枝道5本で、Move の2回目以降の中央値が50 ms以内
// 再生を一時停止した状態で ShowPreview を30回 → 仮の部品は1組だけ（見送っていた未確認の点）
```

- [ ] **手順2: 失敗を確かめる** Unityのテスト → `RoadGrabber` がないという `error CS`。最後の1行だけは今のコードで先に試し、重なるなら直す。重ならないなら、テストだけを残す
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** Unityのテスト → 失敗0
- [ ] **手順5: コミット** `引いた道路をつかんで直せるようにする`

---

### Task 6: まとめて選ぶ、消す、高さの微調整

**ファイル:**

- 作成: `Pkg/Editor/Editing/SelectionBox.cs`
- 変更: `RoadDrawingTool.cs`
- テスト: `Pkg/Tests/Editor/RoadSelectingTests.cs`

**受け渡し:**

- 使う: `RoadSelection`、`RoadEditing.Lift` と `Delete`、`RoadDrawingTool.Commit`
- 出す: `internal sealed class SelectionBox`。`Rect Area`、`bool Contains(RoadNetworkComponent component, Vec3 position)`（画面での位置で比べる。カメラの後ろの点は含めない）

- `Selection.Prune` は、Ctrl+Z、やり直し、`Commit` のあとと、入力を受け取るたびに呼ぶ。設定画面やスクリプトからの変更にも合わせるため。
- 端だけを選んでDeleteしたときは「端だけは消せません。道路を選んでください」、道路の途中に付いた端だけを選んでPageUpしたときは「道路の途中に付いた端の高さは変えられません。先に切り離してください」と画面に出す。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// Shift + クリックで道路2本 → RoadIds が2つ、引く点は0。1本をもう一度 → 1つ
// Shift + クリックで角 → Points に1つ。Shiftなしで別の角をクリック → その角だけ
// Shift + ドラッグで角2つを囲む → 2つとも選ばれ、道路網は変わらない。何もない所からでも、道路の上からでも同じ
// Shift + クリックで、道路の端の0.5 m外 → 選ばずに、引く点が1つ置かれる（今の Shift_StopsSnapping も通る）
// カメラの後ろにある点 → 囲んでも選ばれない
// 2つ以上選び、その1つをつかんで動かす → 全部が動き、Undo 1回で戻る
// 選んで SoftDelete → 選んだ道路と角が消え、道路網のオブジェクトは残る。Undo 1回で戻る
// 選ばずに SoftDelete、端だけ選んで SoftDelete、引いている途中の SoftDelete → 道路も道路網も残る
// 角を選んで PageUp、Shift + PageUp、Ctrl + PageDown → 高さは 0.1、1.1、1.09。HeightOffset は変わらない
// 何も選ばずに PageUp → HeightOffset だけ変わる
// 角を選び、Undo で角の数が変わる → その角の選択が外れ、続けて Delete しても別の角は消えない
// 選んでいるときの Esc → 選択だけが外れ、道具は残る
// 道路を引き終える → 何も選ばれていない。引き始める → 選択が外れる
```

- [ ] **手順2: 失敗を確かめる** Unityのテスト → 選択が空のままで失敗
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** Unityのテスト → 失敗0
- [ ] **手順5: コミット** `まとめて選ぶ、消す、高さを微調整する操作を追加`

---

### Task 7: 右クリックのメニューと、選んだものの欄

**ファイル:**

- 作成: `Pkg/Editor/Editing/RoadMenu.cs`、`RoadMenuItem.cs`、`SelectionPanel.cs`
- 変更: `RoadDrawingTool.cs`、`RoadDrawingOverlay.cs`、`RoadEditing.cs`
- テスト: `Pkg/Tests/Editor/RoadMenuTests.cs`、`RoadEditingTests.cs`

**受け渡し:**

- 出す: `RoadEditing` に `SetType(editor, selection, string typeId)`、`SetRadius(editor, selection, double? radius)`（null は「いつも最大」）、`BeginFree(editor, RoadPointId corner)`、`EndFree(editor, RoadPointId corner)`
- 出す: `sealed class RoadMenuItem { string Path; bool IsChecked; bool IsEnabled; Action Run }`
- 出す: `static class RoadMenu`。`IReadOnlyList<RoadMenuItem> Items(RoadDrawingTool tool, RoadGrip grip)`、`void Show(RoadDrawingTool tool, RoadGrip grip)`（`GenericMenu` で出す）。中身と表示を分け、中身だけをテストする
- 出す: `static class SelectionPanel`。`VisualElement Create(Func<RoadDrawingTool> findTool)`

メニューの中身。右クリックしたものが選ばれていなければ、それだけを選んでから出す。

| 項目 | 出るとき | 動き |
|---|---|---|
| 種類/（一覧） | いつも | 選んだ道路の種類を替える。点だけなら、その点の道路。今の種類に印 |
| 半径/いつも最大、10、15、20、30、50、100 m | 角かカーブ | 半径を決める。今の値に印 |
| カーブを細かく直す | 角かカーブ | 制御点を出す。一直線の角では選べない |
| 元のカーブに戻す | 細かく直している角 | 制御点をやめ、前の決め方に戻す |
| 切り離す | 端 | 共有する点か、付いている道路から離す。離す相手がなければ選べない。共有する端では、マウスに近い道路を離す |
| 角を消す | 角かカーブ | 選んだ角を消す |
| 道路を消す | いつも | 選んだ道路を消す。点だけなら、その点の道路 |

選んだものの欄は、道具の欄のいちばん上に置き、選んでいる間だけ出す。中身は次の4つ。

- 「道路 2本、点 3つ」
- 種類で絞り込む: 選んでいる種類の一覧から選ぶと、その種類だけを残す
- 半径（角を選んでいるとき）: 数字で決める。「いつも最大」のボタン
- 選んだ角の値がそろっていなければ、半径の欄は空にする

- [ ] **手順1: 失敗するテストを書く**

```csharp
// Items: Line、Curve、End、Free の角 → 表のとおりの項目。独立した端の「切り離す」は IsEnabled = false
// 種類の名前に "/" → 1つの項目のまま（GenericMenu は "/" で段に分けるので、別の文字に替える）
// 「種類」を実行 → 選んだ2本とも替わり、Undo 1回で戻る
// 「半径/20 m」 → Fixed、20。「いつも最大」 → Largest。Undo 1回ずつ
// 「細かく直す」 → Free になり、その角だけが選ばれ、制御点4つが GripsOf に入る。形は0.01 m以内で同じ
//   制御点をつかんで動かす → 形が変わる。「元のカーブに戻す」 → 前の Mode と Radius
// 「切り離す」 → 点が別になり、相手の道路は変わらない
// 右クリック（動かさない）でメニューが1回出る。右ドラッグ、引いている途中、道路のない所では出ない
//   （メニューを出す処理は、テストで差し替えられるようにする）
// SelectionPanel: 選んでいなければ見えない。絞り込み → KeepType と同じ。半径20 → 選んだ角すべて Fixed 20
//   半径に0、負、NaN → 変えない
```

- [ ] **手順2: 失敗を確かめる** Unityのテスト → `RoadMenu` がないという `error CS`
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** `dotnet test` とUnityのテスト → 失敗0
- [ ] **手順5: コミット** `右クリックのメニューと、選んだものの欄を追加`

---

### Task 8: 印と文字

**ファイル:**

- 作成: `Pkg/Editor/Editing/EditingGuides.cs`
- 変更: `DrawingGuides.cs`、`DrawingText.cs`、`RoadDrawingOverlay.cs`（操作の説明、「元の向き」の入り切り）、`UnityProject/Assets/Tools/Editor/ScenePhotographer.cs`
- テスト: `Pkg/Tests/Editor/DrawingTextTests.cs`、`RoadGrabTests.cs`

**受け渡し:**

- 出す: `static class EditingGuides`。`void Draw(RoadDrawingTool tool, RoadNetworkComponent component)`
- 出す: `DrawingText.DragLabel(EditPreview preview, RoadGrip grip, SnapResult snap)`、`DrawingText.GripHint(GripKind kind)`

描くもの:

- マウスの下の道路と、選んだ道路の印だけを出す。全部の道路に出すと見にくいため。端は四角、角は丸、制御点は小さい丸と、カーブの端への細い線。
- 道路は中心線を太い線で示す。マウスの下は薄く、選んだものは濃くする。
- 四角で囲んでいる間は、その枠。
- つかんでいる間は、案内線、警告の印、マウスの横の文字。

| 場面 | 文 |
|---|---|
| 印の上 | 角を動かす、端を動かす、ここから曲げる、半径を変える、カーブの始まり、カーブの終わり、曲がり方 |
| 端、角を動かしている間 | 吸い付きの名前、前後の区間の長さ `前 45.0 m 後 30.0 m`（端なら `45.0 m`）、半径 |
| 半径を変えている間 | `半径 25.0 m` か `半径 48.2 m（いつも最大）` |
| まとめて動かしている間 | 動いた長さ `12.0 m` |

- [ ] **手順1: 失敗するテストを書く**

```csharp
// GripKind のすべての値に説明がある。SnapKind のすべての値（None を除く）に名前と、欄の入り切りがある
// DragLabel: 角、端、半径、まとめて → 表の文。失敗した仮の表示 → 理由の文
// 選んだ道路、つかんでいる途中、囲んでいる途中、制御点がある状態で Repaint → 例外もエラーの記録もない
// 種類の見つからない道路、端の点がない道路が混ざっていても、Repaint で例外が出ない
```

- [ ] **手順2: 失敗を確かめる** Unityのテスト → `EditingGuides` がないという `error CS`
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** Unityのテスト → 失敗0
- [ ] **手順5: 写真で確かめる** `ScenePhotographer` に `9-editing.png`（まっすぐな所をつかんで曲げた仮の表示と、細かく直したカーブ）を足し、路面と白線が乱れないかを見る。印と文字は写らないので、編集画面の写真を一時的なコードで撮って見る（やり方は `progress.md`）。そのコードはコミットしない
- [ ] **手順6: コミット** `つかめる所の印と、動かしている間の文字を追加`

---

### Task 9: 仕上げ

**ファイル:** `docs/claude/progress.md`、`CLAUDE.md`、`docs/claude/specs/2026-12-24-hand-drawn-road-design.md`

- [ ] **手順1: 全部を確かめる** `dotnet test`、Unityのテスト、`bash tools/check-meta.sh` → すべて成功
- [ ] **手順2: 資料を直す** `progress.md` に、直す操作の決まりとCoreの使い方を書き、解決した見送りの点を消す。設計書の「引いたあとに直す機能」に、操作の決まりを写す。`CLAUDE.md` は100行以内に収める
- [ ] **手順3: コミット** `引いた道路を直す道具の資料を更新`
- [ ] **手順4: 全体をレビューする** 別のレビュー役が1回。重大なものと直したほうがよいものは、再現するテストを書いてから直す
- [ ] **手順5: PRを作る** ユーザーに、次の6つの確認を頼む

  1. 角、端、まっすぐな所、カーブを、狙ったとおりにつかめること。引き始めたいときに、間違ってつかまないこと。
  2. つかんでいる間の表示が、もたつかずに付いてくること。
  3. Shiftでの選択と囲み、Deleteが、思ったとおりに動くこと。
  4. 右クリックのメニューが出て、右ドラッグでは視点が動くこと。
  5. 制御点でカーブを直せること。Ctrlでのゆっくりした動きが、ちょうどよいこと。
  6. 印と文字が見やすいこと。
