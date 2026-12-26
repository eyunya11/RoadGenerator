# 線、横断歩道、止まれ 実装計画

> **実行するエージェントへ:** superpowers:subagent-driven-development または superpowers:executing-plans を使い、タスクごとに進める。進み具合は、各手順のチェックボックス（`- [ ]`）に記録する。

**目標:** 交差点に、横断歩道、停止線、「止まれ」、中央線が日本の決まりどおりに自動で付き、気に入らない所だけを欄で直せるようにする。

**仕組み:** 口の断面と主の道路から設備を決め、その場所を先に求めてから口の位置を決める。線は、できあがった路面の三角形を線の形に切り、色だけを変えて作る。手で変えた所と途中の横断歩道だけを保存する。

**使うもの:** Unity 6000.3.16f1、Unity Test Framework、C# 9.0、NUnit、Blender 5.2（標識のモデルだけ）

**設計書:** [2026-12-25-intersections-design.md](../specs/2026-12-25-intersections-design.md)。この計画は「作る順番」の2つ目を扱う。寸法の出典は [road_standards.md](../road_standards.md)。

**ここで作らないもの:**

- 信号機と色の動き（3つ目のPR）。信号が付く交差点では、このPRでは停止線と横断歩道だけが見える。
- 点字ブロック（4つ目）、交差点をクリックして選ぶ操作と画面の印（5つ目）、矢印（6つ目）。

## 設計書から変える所

作り方を詰めて、変えたほうがよいと判断した所。この計画の了解で決まりとし、Task 11で設計書に写す。

| 設計書 | この計画 | 理由 |
|---|---|---|
| 文字は路面の5 mm上に別に置く | 横断歩道と同じく、路面を切り分けて同じ高さに作る。遠くで省くのは同じ | 仕組みが1つで済み、坂でも沈まず、遠くでちらつかない |
| 角の変更、幅を変える入れ物、押しボタンの有無を最初から用意する | 使うPR（5つ目、6つ目、3つ目）で足す | 項目を足すたびに版を上げるので、先に空で作っても手間が減らない |
| 中央線のない側に「止まれ」 | 丁字路だけは、中央線があっても突き当たる側に付ける | 警察庁の基準が、突き当たる側としている |
| まとまった交差点では、小さい番号の変更を使う | 交差点全体の変更はそのとおり。口ごとの変更は、口のある場所の番号に付け、まとまっても使い続ける | 口の変更どうしは、ぶつからないため |

## 全体の制約

- 名前空間は `RoadGenerator.Core`、`RoadGenerator.UnityRuntime`、`RoadGenerator.UnityEditorTools`。1ファイル1型。privateフィールドは `_camelCase`。
- `Pkg/` は `Packages/com.eyunya11.roadgenerator/`、`Core/` は `Pkg/Runtime/Core/`。保存するデータは `Core/Network/`、設備は `Core/Junctions/`、線は新しい `Core/Marks/` に置く。Coreのテストは `tests/RoadGenerator.Core.Tests/`（publicの型だけが見える）、Unityのテストは `Pkg/Tests/Editor/`。
- Coreは .NET Standard 2.1 と C# 9.0。`UnityEngine` とNuGetパッケージに依存させない。`record` と `init` は使わない。
- `RoadNetworkEditor` は1000行を超えているので、新しい操作の中身は別のクラスに書き、エディタには入り口だけを足す。
- 長さはメートル、左右は始点から終点を見た向き、車は左側通行。同じ入力からは同じ結果を出す。
- 画面の文は日本語。メニューの名前は `DrawingText.InMenu` を通す。
- ブランチは `feature/junction-markings`。git worktreeは使わない。コミットメッセージは日本語。
- Unityのテストは、CLAUDE.mdのEditModeのコマンドで実行する。**先に、エディタで `UnityProject` を開いていないことを確かめる。開いていたら閉じてもらい、勝手に終了させない。** 以下「Unityのテスト」と書く。
- ファイルを足したタスクでは、Unityで一度開いてできた `.meta` も同じコミットに入れ、`bash tools/check-meta.sh` の終了コード0を確かめる。
- `UnityProject/ProjectSettings/URPProjectSettings.asset` はコミットに入れない。

## 先に試して分かったこと

捨てる試作で、PR #9の交差点のメッシュ600通り（標準の5種類、30〜150度、坂つき）の口の近くに、縞3本と停止線を切り込んだ。

- すき間は0、面積のずれは0.000001 m²未満。角の曲がりや中央分離帯は特別に扱わなくてよく、縁石からはみ出す分は勝手に切れる。
- **三角形のままではなく、頂点の番号を並べた面のまま切る**。辺を切ったら、隣の面の同じ辺にも同じ点を入れる。こうするとすき間ができない。
- 点を「線の上」とみなす幅は0.01 mm。1 mmにすると、600通りのうち3つですき間が出た。
- 縞1本あたり約25枚の三角形が増える。街の2車線の十字で約1,300枚の見込み。時間は交差点1つで約1 ms。

## 主な決まり

「提案」は、基準に数字がなく、ここで決めた値。

| 項目 | 決まり |
|---|---|
| 交差点の種類 | 中央線のある口が3つ以上なら、どれかに歩道があれば信号、なければ止まれ。1つか2つなら止まれ。0ならなし。中央分離帯は中央線と同じに扱う |
| 「止まれ」と停止線が付く口 | 信号: 停止線だけを、すべての口に。止まれ: 両方を、主でない口に。ただし中央線のある口とない口が交わる十字では、中央線のない口に |
| 横断歩道が付く口 | その口の道路の両側に歩道がある。止まれの交差点では、さらに主でない。なしの交差点では付けない |
| 入る車線がない口 | 停止線も「止まれ」も付けない。手でも付けられない |
| 基準の線 | 交わる道路の車道の縁の延長が、この道路の左右の縁と交わる2点を結ぶ線 |
| 横断歩道 | 基準の線から3 m離す。幅4 m、中央線のない道路では3 m。縞と間は0.45 m。車道の中央から左右へ対称に、縁石まで並べる |
| 斜めの横断歩道 | 縞は道路に沿った向きのまま、基準の線に合わせて1本ずつずらす。ずれは30度分まで（提案）。それより斜めなら、交差点から離れる側へ寄せる |
| 停止線 | 道路に直角、太さ0.45 m。横断歩道の2 m手前。なければ基準の線のいちばん遠い所から2 m手前。入る車線の幅だけ引く |
| 中央線のない道路の停止線 | 車道が4 m以上なら左半分、4 m未満なら全幅（提案） |
| 「止まれ」の文字 | 停止線の2 m手前から。1文字は長さ2.4 m、幅0.8 m、間は1 m。「止」が停止線の側。入る車線ごとに、その中央 |
| 口の位置 | 角の曲がりの終わりと、停止線（なければ横断歩道）の手前の端から0.3 m先の、遠いほう。文字は口の外へ出てよい |
| 入らないとき | 横断歩道、停止線の順に外して、入る組にする。外したら警告する。文字が道路の端か隣の口までに入らないときも、書かずに警告する |
| 中の線 | 信号: 口から停止線までの線だけを引く。止まれ: それに加えて、主の道路の中央線と車線の線を通し、枝道のない側の外側線も通す。なし: 引かない |
| 中央分離帯 | 信号のある交差点の中と、横断歩道の幅の所では切る |
| 横断歩道の前の歩道 | 横断歩道の幅だけ、縁石と歩道の端を車道から2 cmまで下げる。両側1 mで元に戻す |
| 途中の横断歩道 | 幅と縞は同じ。両側の2 m手前に、入る車線の停止線。停止線の間は、中央線と車線の線を消す |
| 標識の柱 | 口の位置の左側。車道の端から0.65 m外（板の幅0.8 mの半分と、あき0.25 m）。板は入ってくる車へ向ける |
| 置く物 | 交差点の口と、途中の横断歩道の端から2 mまでには置かない |
| 自分自身と交わる道路 | 同じ向きに出る2つの口は見分けず、変更は両方に効く（提案） |
| 短い破線 | 切れ目で1 mより短くなった破線は引かない（提案） |

確かめに使う値（交わりから道路に沿った距離、90度の十字）:

| 組み合わせ | 横断歩道 | 停止線 | 口 |
|---|---|---|---|
| 街×街（4つとも） | 6.50〜10.50 | 12.50〜12.95 | 13.25 |
| 大通り×街の、大通りの口 | 6.50〜10.50 | 12.50〜12.95 | 13.25 |
| 大通り×街の、街の口 | 10.75〜14.75 | 16.75〜17.20 | 18.32（角で決まる） |
| 街×住宅街の、住宅街の口 | なし | 5.50〜5.95 | 7.62（角で決まる） |
| 田舎の2車線×細い道の、細い道の口 | なし | 5.50〜5.95 | 6.25 |

街×住宅街の街の口は6.12、田舎の2車線×細い道の田舎の口は3.62のままで、設備は付かない。

## 見落としやすい点

テストに入れる場所を、かっこに書いた。

- 交差点の真上で道路を分けたり、まとめ直したりしたとき。交わりの番号が変わっても、手で変えた設備が残る（Task 2）。
- 近づけて1つにまとまった交差点を、また離したとき。それぞれの変更が戻る（Task 4）。
- 一方通行の道路が交わるとき。出ていくだけの口に停止線を引かない（Task 3）。
- 道路を動かして、途中の横断歩道が交差点の中や道路の外に来たとき。データを消さずに描くのをやめ、戻せばまた見える（Task 7）。
- 前の版のシーンを開いたとき。設備は見えるが、データも版も変わらない（Task 9）。

---

### Task 1: 変更と途中の横断歩道のデータ

**ファイル:**

- 作成（`Core/Network/`）: `JunctionEdit.cs`、`MouthEdit.cs`、`JunctionControl.cs`、`EquipmentChoice.cs`、`RoadCrosswalk.cs`
- 変更: `RoadNetwork.cs`、`RoadNetworkValidator.cs`、`NetworkProblemKind.cs`、`RoadNetworkDiff.cs`、`Pkg/Runtime/Unity/ProblemText.cs`
- テスト: `JunctionEditDataTests.cs`、`RoadNetworkDiffTests.cs`、`RoadNetworkValidatorTests.cs`

**受け渡し（出す）:**

```csharp
public enum JunctionControl { Auto, Signal, Stop, None }
public enum EquipmentChoice { Auto, On, Off }
[Serializable] public class JunctionEdit
{
    public List<int> PlaceIds;           // 点か交わりの番号。このPRではいつも1つ
    public JunctionControl Control;
    public List<MouthEdit> Mouths;       // この場所から出る口だけ
    public bool IsEmpty { get; }         // すべて自動
    public JunctionEdit Clone();
}
[Serializable] public class MouthEdit
{
    public int RoadId; public bool LeavesForward;
    public EquipmentChoice Crosswalk, StopLine, StopSign;
    public MouthEdit Clone();
}
[Serializable] public class RoadCrosswalk { public int Id; public int RoadId; public double Distance; public RoadCrosswalk Clone(); }
// RoadNetwork: List<JunctionEdit> JunctionEdits、List<RoadCrosswalk> Crosswalks、FindCrosswalk(int id)、
//   CurrentVersion = 5、internal const int EquipmentVersion = 5
// NetworkProblemKind: MissingCrosswalkRoad、CrosswalkOffRoad、MissingJunctionPlace
```

- [ ] **手順1: 失敗するテストを書く**

```csharp
// Clone → 写しの変更、口、横断歩道を変えても、元は変わらない
// 番号9の横断歩道だけがある道路網で編集を始める → 次の番号は10以上
// Diff: 横断歩道の距離、増減 → その道路。変更の種類、口の1項目、増減 → その場所を通る道路すべて
// Validate: 道路がない → MissingCrosswalkRoad。距離が -1、長さ+1 → CrosswalkOffRoad。NaN → InvalidNumber
//   番号の重なり → DuplicateId。場所がない変更 → MissingJunctionPlace。どれも、データは消えない
// 版4のデータ（2つのリストなし）を読む → 空のリスト。版6 → NewerVersion
```

- [ ] **手順2: 失敗を確かめる** `dotnet test --nologo` → `JunctionEdit` がないというコンパイルエラー
- [ ] **手順3: 書く** `ProblemText` には「横断歩道の道路がありません」「横断歩道の場所が道路の外にあります」「手で変えた交差点が見つかりません」を足す
- [ ] **手順4: 成功を確かめる** `dotnet test --nologo` → 失敗0
- [ ] **手順5: コミット** `交差点の設備の変更と、途中の横断歩道を保存できるように`

---

### Task 2: 変える操作と、道路の編集に付いてくる動き

**ファイル:**

- 作成（`Core/Network/`）: `EquipmentEditing.cs`（変える操作の中身）、`JunctionEditUpdater.cs`（番号と向きの付け替え）
- 変更: `RoadNetworkEditor.cs`、`RoadPropagation.cs`（`isNeeded` と `Update`）、`Core/Tidying/RoadSplitter.cs`、`EditError.cs`
- テスト: `EquipmentEditingTests.cs`、`JunctionEditFollowTests.cs`、`RoadCrosswalkTests.cs`

**受け渡し（出す）:**

```csharp
// RoadNetworkEditor
public EditResult SetJunctionControl(int placeId, JunctionControl control);
public EditResult SetMouths(IReadOnlyList<(int PlaceId, MouthEdit Edit)> mouths);  // 同じ口の前の変更と入れ替える
public EditResult ClearJunctionEdits(IEnumerable<int> placeIds);
public EditResult AddCrosswalk(int roadId, double distance);
public EditResult MoveCrosswalk(int crosswalkId, double distance);
public EditResult RemoveCrosswalk(int crosswalkId);
// EditError: NoRoom（道路の端、交差点の口、ほかの横断歩道に近すぎる）
```

**進め方:**

- `SetMouths` で、すべて自動になった口は消し、`IsEmpty` になった `JunctionEdit` も消す。
- 途中の横断歩道は、場所ごとの変更（`Ranges`）と同じ所で `DistanceMapper` を使って移す。分ける操作では、中心がある側の道路に付ける。
- 向きを変える、分ける、まとめる操作では、口の `RoadId` と `LeavesForward` を、それぞれの操作の中で付け替える。
- 場所の番号は、`Done` で交わりを直したあとに見る。前の場所がなくなっていたら、0.5 m以内に新しくできた場所へ付け替える。なければ消す。
- `NoRoom` は、横断歩道と両側の停止線、さらに2 mが、道路の端、口、隣の横断歩道までに入らないとき。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// SetJunctionControl(Stop) → 版5。Auto に戻す → JunctionEdits は空。知らない場所 → NotFound で、何も変わらない
// SetMouths を2回 → 口は1つのまま、後の値。全部 Auto → 消える
// 十字で口の横断歩道を Off にしてから、
//   道路を横へ20 m → 残る。向きを変える → LeavesForward が反対。交わりの手前10 mと先10 mで分ける → 口の道路の番号だけが正しく変わる
//   交わりの真上で分ける → 変更は新しい点の番号に付き、4つの口は同じ向きを指す。まとめ直す → 新しい交わりの番号に付く
//   片方の道路を消す → 変更も消える。平行に写す → 写した側に変更はない
// 横断歩道: 角を動かす、延ばす → 同じ場所（誤差1 cm）。分ける、まとめる、向きを変える → 場所は変わらない
//   道路を消す → 消える。平行に写す → 写した側には付かない
// AddCrosswalk: 端から3 m、口から3 m、ほかから5 m → NoRoom。NaN → NotFinite。真ん中 → 成功
```

- [ ] **手順2: 失敗を確かめる** `dotnet test --nologo` → コンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** `dotnet test --nologo` → 失敗0
- [ ] **手順5: コミット** `設備の変更と横断歩道が、道路の編集に付いてくるように`

---

### Task 3: 設備の決め方

**ファイル:** 作成（`Core/Junctions/`）: `EquipmentRules.cs`、`MouthTraits.cs`、`MouthEquipment.cs`。テスト: `EquipmentRulesTests.cs`

**受け渡し（出す）:**

```csharp
public sealed class MouthTraits   // 口の所の断面と、交差点の中での役目
{
    public bool HasCenterLine, HasSidewalk, HasBothSidewalks, IsMain, HasEntry;   // HasEntry: 入る車線がある
}
public sealed class MouthEquipment { public bool HasCrosswalk, HasStopLine, HasStopSign; }
public static class EquipmentRules
{
    static JunctionControl ControlFor(IReadOnlyList<MouthTraits> mouths);     // Auto は返さない
    static IReadOnlyList<MouthEquipment> Decide(
        IReadOnlyList<MouthTraits> mouths, JunctionControl control, IReadOnlyList<MouthEdit> edits);  // edits は口と同じ並び。なければ null
}
```

あとで場所の性格を足せるように、決めるのはこのクラスだけにする。種類を手で変えたときは、変えた種類の決まりで口の自動の分も決め直す。「止まれ」を手でオンにできるのは、種類が `Stop` のときだけ。停止線と横断歩道は、種類を問わず手で決められる。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// 設計書の表の4行すべて。2行目は歩道なしの2車線どうし。中央分離帯だけの道路は、中央線があるのと同じ
// 丁字: 中央線のある道路に、ない枝道 → 枝道に止まれ。ない道路に、中央線のある枝道 → 突き当たる枝道に止まれ
// 十字: 中央線のある口2つが主でない → それでも、中央線のない口に止まれ
// 横断歩道: 片側だけ歩道 → なし。止まれで主の口 → なし。手で On → 付く
// 出ていくだけの口 → 停止線も止まれもなし。On にしても付かない。横断歩道は付く
// 手で Stop → 停止線と止まれが主でない口だけに変わり、手で Off にした横断歩道は Off のまま
// Signal で StopSign を On → 付かない。None → すべてなし。None で StopLine を On → 停止線だけ付く
```

- [ ] **手順2: 失敗を確かめる** `dotnet test --nologo` → コンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** `dotnet test --nologo` → 失敗0
- [ ] **手順5: コミット** `交差点に付ける設備を、断面から決められるように`

---

### Task 4: 設備の場所と口の位置

**ファイル:**

- 作成（`Core/Junctions/`）: `MouthLayout.cs`、`MouthPlanner.cs`
- 変更: `JunctionOutline.cs`（`Finish`）、`JunctionRoad.cs`、`SolvedJunction.cs`、`JunctionCache.cs`、`Junction.cs`、`JunctionMouth.cs`、`JunctionRules.cs`（`CutsMedian` を消す）、`JunctionChecker.cs`、`Core/Checks/RoadWarningKind.cs`、`Pkg/Editor/Drawing/DrawingText.cs`
- テスト: `MouthLayoutTests.cs`、`JunctionFinderTests.cs`、`JunctionCheckerTests.cs`

**受け渡し:**

- 使う: `EquipmentRules`、`RoadNetwork.JunctionEdits`
- 出す:

```csharp
public sealed class MouthLayout   // 距離は、すべて道路に沿った距離
{
    MouthEquipment Equipment; bool IsReduced;          // IsReduced: 入らずに外した物がある
    double CrosswalkWidth;                             // なければ0
    double CrosswalkStartAt(double left);              // 横の位置ごとの、交差点側の端
    double StopLineStart, StopLineEnd;                 // 交差点側と手前側。なければ、あるとした場合の場所
    IReadOnlyList<(double Left, double Right)> EntryLanes;  // 入る車線の幅
    double? TextStart;                                 // 「止」の交差点側の端。書かなければ null
}
// Junction: JunctionControl Control。CutsMedian は Control == Signal と同じ
// JunctionMouth: MouthLayout Layout
// RoadWarningKind: NoRoomForEquipment（道路が短く、横断歩道か停止線か「止まれ」の文字が入らない）
```

**進め方:**

- `Finish` は、角の大きさ → 主の口 → 設備 → 口の距離、の順に決める。主の口は幅と向きだけで決まるので、先に求められる。
- 中央線と歩道は、角の終わりの所の断面（`SectionPlan`。場所ごとの変更も効く）から読む。
- 全体の変更は、含まれる場所のいちばん小さい番号のものを使う。口の変更は、その口の場所の番号で探す。
- まとめるかどうかは今までどおり口の距離で比べる。停止線の分だけ、まとまる範囲が広がる。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// 「確かめに使う値」の表のすべて（誤差1 cm）
// 街×街 60度 → 横断歩道の両端の差が、直角のときから30度分。停止線は直角。横断歩道のどこからも2 m以上離れる
//   40度 → ずれは30度分で止まり、縁の延長から3 m以上離れる
// 中央線のない道路の歩道つき → 横断歩道の幅3 m。住宅街（車道4 m）→ 停止線は左半分。細い道（3 m）→ 全幅
// 場所ごとの変更で、口の所だけ中央線なし、歩道なし → 設備も変わる
// 交わりから15 mで終わる住宅街（相手は街）→ 停止線はあり、文字なし、NoRoomForEquipment
// 街×街の片方が、交わりから12 mで終わる → 横断歩道がなくなり、停止線は5.50〜5.95。5.8 mで終わる → 停止線もない。どちらも警告が出る
// 間26 mの街×街 → 1つにまとまる。28 m → 2つ。間26 mの街×住宅街 → 2つのまま
// 2つの十字を別々に「止まれ」「なし」に変え、近づける → 小さい番号の「止まれ」。離す → 元の2つに戻る。口の変更は、ずっと効く
// 信号に変えた 大通り×住宅街 → 分離帯が切れる。止まれに変えた 大通り×街 → 切れない
```

- [ ] **手順2: 失敗を確かめる** `dotnet test --nologo` → コンパイルエラー
- [ ] **手順3: 書く** 文は「道路が短く、横断歩道、停止線、「止まれ」の一部が入らない」
- [ ] **手順4: 成功を確かめる** `dotnet test --nologo` → 失敗0。前からあるテストで口の距離が変わるものは、この計画の決まりで説明できることを1つずつ確かめてから直す
- [ ] **手順5: コミット** `停止線と横断歩道が入るように、交差点の口を決める`

---

### Task 5: 路面に線を切り込む

**ファイル:** 作成（`Core/Marks/`）: `RoadMark.cs`、`MarkCutter.cs`、`RoadExtras.cs`。変更: `Core/Mesh/RoadMeshChunkBuilder.cs`、`RoadMeshPartBuilder.cs`、`RoadMeshBuilder.cs`、`Core/Objects/RoadObjectPlacer.cs`。テスト: `RoadMarkTests.cs`、`MeshAssert.cs`

**受け渡し（出す）:**

```csharp
public sealed class RoadMark   // 上から見た凸の四角。はじめの2辺が、道路を横切る辺
{
    RoadMark(Vec2 nearLeft, Vec2 nearRight, Vec2 farRight, Vec2 farLeft, SurfaceKind surface);
}
internal sealed class MarkCutter
{
    // アスファルトの面だけを切り、mark の内側の面を mark.Surface に移す。位置、法線、UVは辺の上でなめらかに決める
    void Cut(IReadOnlyList<RoadMark> marks);
}
public sealed class RoadExtras   // 交差点と横断歩道から決まる、道路のメッシュへの注文
{
    RoadExtras(IReadOnlyList<RoadGap> gaps, IReadOnlyList<RoadMark> marks);
    IReadOnlyList<RoadGap> Gaps; IReadOnlyList<RoadMark> Marks; static RoadExtras None;
}
// RoadMeshBuilder.Build と RoadObjectPlacer.Place: 最後の引数を、gaps から RoadExtras に替える（引数なしの形は残す）
// RoadMeshChunkBuilder: void AddMarks(IReadOnlyList<RoadMark> marks)。Build の前に呼ぶ
```

**進め方:** 「先に試して分かったこと」の方法で書く。四角の辺ごとに、面を内と外に分ける。道路を横切る辺から先に切ると、外側の面が細かくならない。同じ位置で法線が違う頂点（舗装の折れ目）は、位置で同じ点とみなして隣の面を探す。最後に、細長い三角形ができにくい頂点から順に切り取って三角形にする。先に塗った線は、後の線で塗り替えない。線に触れない面は、元の三角形のまま残す。

- [ ] **手順1: 失敗するテストを書く**（`RoadMeshBuilder.Build` に線を渡して確かめる）

```csharp
// まっすぐな道路に4×0.45の四角 → 白の面積が1.80増え、アスファルトが1.80減る（誤差1e-4）。下向きの面なし
// 上り5 %とカーブ → 切った後のどの頂点も、切る前の面の上（誤差0.1 mm）
// 面の頂点を通る、辺に重なる、縁からはみ出す四角 → 面積の合計が元と同じで、開いた辺は道路の外周だけ
// RoadExtras.None → 前と完全に同じメッシュ
// 2つの四角が重なる → 重なりは先の色のまま。面のない所の四角 → 前と完全に同じ
// 決まった種から作る300通りの向きと大きさ → すべて、すき間0、面積の合計が元と同じ
```

- [ ] **手順2: 失敗を確かめる** `dotnet test --nologo` → コンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** `dotnet test --nologo` → 失敗0
- [ ] **手順5: コミット** `路面と同じ高さに、線を切り込めるように`

---

### Task 6: 交差点の中の線と、歩道の切り下げ

**ファイル:**

- 作成（`Core/Marks/`）: `CrosswalkMarks.cs`、`JunctionMarks.cs`
- 変更: `Core/Junctions/JunctionMeshBuilder.cs`、`JunctionEdge.cs`、`JunctionStretch.cs`、`JunctionSurface.cs`（分離帯）、`Core/Section/KerbDrops.cs`
- テスト: `JunctionMarkTests.cs`、`JunctionMeshTests.cs`、`JunctionMeshSpeedTests.cs`

**受け渡し（出す）:**

```csharp
internal static class CrosswalkMarks { static IEnumerable<RoadMark> Create(RoadShape shape, Func<double, double> startAt, double width, double left, double right); }
public static class JunctionMarks { static IReadOnlyList<RoadMark> Create(RoadIndex index, Junction junction, MeshQuality quality); }
```

**進め方:**

- 縞は、横断歩道の幅の真ん中で縁石に当たる所まで並べる。はみ出す分は、切り込むときに消える。
- 口から停止線までの線と、主の道路を通す線は、道路の断面の線（`SectionPiece` の線の位置、色、破線）を短い四角の列にして引く。破線の並びは、道路の始点からの距離で決め、道路のメッシュとそろえる。
- 主が2本の端の組のときは、種類が同じで、面が曲線で通っているときだけ線を通す。
- 切り下げは、縁の点を口の道路に沿った距離に直し、横断歩道の範囲なら高さを2 cmまで下げる。角の曲がりの途中でも同じ。
- `Lines` がオフなら線は引かないが、切り下げは作る（当たり判定のため）。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// 街×街 → 白の縞が4か所。縞の間隔0.90。いちばん外の縞と縁石の間は0.9 m未満。停止線は、入る側の半分だけ
//   停止線より内側に、縞のほかの線がない。停止線の手前に、中央線が口まで続く
// 大通り×住宅街 → 大通りの中央分離帯と車線の線が通る。枝道のない側の外側線が通り、ある側は口で終わる
// 住宅街×住宅街 → 中に線がない。5本の端で信号 → 縞が5か所
// 主が2本の端で同じ種類 → 中央線が続く。種類が違う → 引かない
// 破線: 道路と交差点の境目をまたいでも、並びが10 mごとのまま。1 m未満の切れ端がない
// 縁石: 縞の前で0.020、1 m離れると元の高さ。歩道の面も段差なく続く。横断歩道を Off → 下がらない
// 手で大通りを渡る横断歩道を付ける → 分離帯が、横断歩道の幅だけ切れ、切り口がふさがる
// 前からある、決まった種の1000通り → 線を足しても、「十字の面」の条件にすべて合格する
// 口の頂点: 道路の頂点は、すべて交差点側にもある。交差点側に増えた点は、その間の辺の上
// 速さ: 1 kmの道路1本と交差点5つ → Releaseで40 ms以内。当たり判定用のメッシュ → 白の面がない
```

- [ ] **手順2: 失敗を確かめる** `dotnet test --nologo` → コンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** `dotnet test --nologo`、`dotnet test -c Release --nologo --filter JunctionMeshSpeed` → 失敗0
- [ ] **手順5: コミット** `交差点に横断歩道と停止線を引く`

---

### Task 7: 「止まれ」の文字と、途中の横断歩道

**ファイル:**

- 作成（`Core/Marks/`）: `StopText.cs`、`PlacedCrosswalk.cs`
- 変更: `Core/Marks/RoadExtras.cs`、`Core/Drawing/RoadIndex.cs`、`Core/Mesh/RoadMeshBuilder.cs`、`MeshQuality.cs`、`Core/Section/SectionPlan.cs`、`Core/Objects/RoadObjectPlacer.cs`、`Core/Junctions/JunctionMarks.cs`、`JunctionChecker.cs`、`Core/Checks/RoadWarningKind.cs`、`Pkg/Editor/Drawing/DrawingText.cs`
- テスト: `StopTextTests.cs`、`CrosswalkMeshTests.cs`、`RoadMeshGapTests.cs`、`RoadObjectPlacerTests.cs`、`JunctionCheckerTests.cs`

**受け渡し（出す）:**

```csharp
// RoadExtras に足す: IReadOnlyList<RoadMark> Texts、IReadOnlyList<PlacedCrosswalk> Crosswalks、IEquatable<RoadExtras>（中身で比べる）
public sealed class PlacedCrosswalk { int Id; double Start, End, ClearStart, ClearEnd; bool IsVisible; }  // Clear: 停止線の外側まで
public static class StopText { static IReadOnlyList<RoadMark> Create(RoadShape shape, double start, int sign, double center); }
// RoadIndex: RoadExtras ExtrasOf(int roadId)
// MeshQuality: bool RoadText = true。AtLevel(1) から先と Collision ではオフ
// RoadWarningKind: HiddenCrosswalk（交差点か道路の端に近く、横断歩道を描けない）
```

**進め方:**

- 文字は、縦2.4 m、横0.8 mの枠の中の四角の組で、自分で形を決める。縦の線は0.15 m、横の線は0.30 m。「ま」の輪と「れ」の曲がりは、短い四角をつないで作る。重なってもよい。入ってくる車から読める向きにする。
- 口をまたぐ文字は、同じ四角を道路と交差点の両方へ渡す。それぞれが自分の面の分だけを切る。
- 途中の横断歩道の所は、`SectionPlan` で中央線と車線の線を消し、縁石を下げ、分離帯を切る。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// StopText: 3文字とも0.8×2.4の枠の中。全体の長さ9.2。「止」がいちばん交差点に近い。間は1 m。同じ道路の逆向き → 点対称
// 田舎×田舎（口10.57、文字は7.95から）→ 「止」が口をまたぎ、道路と交差点の白の面積の合計が、文字の面積と同じ（誤差1 %）
// 2車線で入る口 → 文字が2組。AtLevel(1) → 文字なし、停止線と縞はあり
// 途中の横断歩道（街、50 m）→ 縞が48〜52、停止線が45.55〜46と54〜54.45、それぞれ左側の車線だけ
//   46〜54に中央線がない。縁石の高さは0.020。大通り → 分離帯が48〜52で切れる。歩道のない道路でも作れる
//   カーブ、上り5 % → 路面にすき間なし
// 道路を動かして、横断歩道が口の中や道路の外に来る → 描かず、HiddenCrosswalk。データは残る。戻す → また見える
// 街路樹 → 横断歩道の端から2 m以内にない。ほかの木の位置は変わらない
// 切れ目と横断歩道で1 m未満になった破線 → 引かない
```

- [ ] **手順2: 失敗を確かめる** `dotnet test --nologo` → コンパイルエラー
- [ ] **手順3: 書く** 文は「交差点か道路の端に近く、横断歩道を描けない」
- [ ] **手順4: 成功を確かめる** `dotnet test --nologo` → 失敗0
- [ ] **手順5: コミット** `「止まれ」の文字と、道路の途中の横断歩道を引く`

---

### Task 8: 「止まれ」の標識のモデル

作業はサブエージェントに任せる（ユーザーの指定）。Task 1のあとなら、いつ始めてもよい。返事を待つ間は、Task 9を先に進める。

**ファイル:** 作成: `tools/models/stop_sign.py`（Blenderで開かずに作れる形）、`Pkg/Runtime/Unity/Standard/Models/StopSign.fbx`

- [ ] **手順1: 寸法を確かめる** 標識令の別表第二で、一時停止の板の大きさ、縁の幅、文字の並びを確かめ、`road_standards.md` に出典と一緒に書く。板の一辺が0.8 mでなければ、「主な決まり」の柱の位置も直す
- [ ] **手順2: サブエージェントに頼む** 渡す条件は次のとおり
  - 赤い逆三角形に白い縁と「止まれ」「STOP」。裏、柱、金具は灰色。板の下の端は、立つ面から1.8 m。柱の太さは約6 cm。
  - 近くの形は1,500枚まで、遠くの形は100枚まで。文字は形で作り、画像とフォントを使わない。角は丸め、すぐ近くで見ても粗くしない。
  - 原点は柱の根元、上が+Y、板の表が+Z。単位はm。材質は赤、白、灰色の3つまで。
  - 実在の製品、メーカーの印、管理番号の札を写さない。手順1で書いた資料だけを渡す。
- [ ] **手順3: Claudeが確かめる** 面の数、大きさ、向き、裏返った面がないこと。Unityで、近く（1.5 m）、10 m、50 mと裏から写真を撮る
- [ ] **手順4: ユーザーに写真を見せ、了解をもらう** 了解をもらうまでは、コミットせず、モデルの組にも入れない
- [ ] **手順5: コミット** `「止まれ」の標識のモデルを足す`

---

### Task 9: Unityで表示する

**ファイル:**

- 作成: `Core/Junctions/JunctionObjects.cs`
- 変更: `Pkg/Runtime/Unity/JunctionView.cs`、`RoadView.cs`、`RoadNetworkComponent.cs`、`RoadObjectSet.cs`、`UnityProject/Assets/Tools/Editor/StandardAssetBuilder.cs`
- テスト: `JunctionObjectTests.cs`、`Pkg/Tests/Editor/JunctionDisplayTests.cs`、`EquipmentDisplayTests.cs`

**受け渡し（出す）:**

```csharp
public enum JunctionObjectKind { StopSign }
public sealed class JunctionObject { JunctionObjectKind Kind; Vec3 Position; Vec2 Facing; }   // Facing: 板の表の向き
public static class JunctionObjects { static IReadOnlyList<JunctionObject> Place(RoadIndex index, Junction junction); }
// RoadObjectSet: _stopSign。空なら標識を置かない
```

`RoadObjectKind` には足さない。種類や範囲の欄に、街路樹と並んで出てしまうため。道路を作り直すかどうかは、`GapsOf` の代わりに `ExtrasOf` を比べる。交差点は、場所と切れ目に加えて、種類と口ごとの `MouthLayout` も比べる。標識は `quality.Objects` がオフなら置かない。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// JunctionObjects: 街×住宅街 → 標識2つ。口の位置で、道路の中央から 2 + 0.65 m、入る車から見て左。向きは交差点の外
//   高さ: 歩道があれば歩道の面、なければ道路の縁の高さ。信号、なし → 0
// Unity: 住宅街を交わらせる → 標識が2つ見える。組の欄が空 → 0で、エラーなし。置く物オフ → 0
// 「止まれ」→「なし」→ 標識と線が消える。Undo 1回で戻る
// 横断歩道を足す → その道路だけが作り直される。口の横断歩道を Off → 関係ない交差点は同じオブジェクトのまま
// 種類を、歩道のないものに替える → 設備が決め直され、手で変えた口はそのまま
// 引いている途中の見本にも、横断歩道と停止線が出る。元のデータは変わらない
// 版4のデータを開く → 設備が見える。Version は4のまま、シーンは変更ありにならない
// 当たり判定: 横断歩道の前の歩道を、2 cmの段差で越えられる。口の境目の段差は5 mm以下
```

- [ ] **手順2: 失敗を確かめる** Unityのテスト → コンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** `dotnet test --nologo` とUnityのテスト → 失敗0
- [ ] **手順5: 速さを測る** 1 kmの道路1本と交差点5つで、角を動かす仮の表示を20回。中央値を `progress.md` に書く。50 msを超えたら直す（今は約11 ms）
- [ ] **手順6: コミット** `横断歩道と「止まれ」をUnityで表示する`

---

### Task 10: 設備の欄と、途中の横断歩道の操作

先に `unity:using-unity` の `ui` を読む。

**ファイル:**

- 作成（`Pkg/Editor/Editing/`）: `JunctionPanel.cs`、`JunctionSelection.cs`、`EquipmentText.cs`、`CrosswalkGrabber.cs`
- 変更: `JunctionMenu.cs`、`RoadMenu.cs`、`Pkg/Editor/Drawing/RoadDrawingTool.cs`、`RoadDrawingOverlay.cs`、`DrawingGuides.cs`、`Core/Editing/RoadEditing.cs`
- テスト: `Pkg/Tests/Editor/JunctionPanelTests.cs`、`CrosswalkToolTests.cs`、`JunctionMenuTests.cs`

**画面:**

| 場所 | 出るもの |
|---|---|
| 交差点の中で右クリック | 「設備を変える」。その交差点を選び、欄を出す。口に1、2、3…の番号を画面に出す |
| 欄の1段目 | 「種類」: 自動（信号）、信号、止まれ、なし |
| 2段目 | 「口」: すべての口、1、2、3… |
| 3〜5段目 | 「横断歩道」「停止線」「止まれ」: 自動（あり）、あり、なし |
| 6段目 | 「すべて自動に戻す」 |
| 道路の途中で右クリック | 「横断歩道を付ける」。入らない所では灰色で「（交差点か道路の端に近いため）」 |
| 途中の横断歩道の上で右クリック | 「横断歩道を消す」 |
| 道路を1本選んでいる間 | 途中の横断歩道に印。つかむと道路に沿って動く |

- 「自動（…）」のかっこには、今の自動の結果を出す。段の場所は、種類が変わっても動かさない。
- 使えない段は灰色にし、すぐ下に理由を出す。信号となしの交差点の「止まれ」は「種類を「止まれ」にすると使えます」。入る車線のない口は「この口から入る車線がありません」。入らずに外れた物は「道路が短く、入りません」。
- 「すべての口」で値がそろっていなければ、混ざっている表示にする。変えると、すべての口に入る。
- 信号を選んでも、信号機は次のPRまで出ない。「信号機は、次の更新で付きます」と1行出す。
- 欄は、Escキー、ほかの道路や点を選ぶ、交差点がなくなる、のどれかで消える。まとまったり離れたりしたら、選んだ場所を含む交差点に付け替える。
- 横断歩道をつかんで、入らない所へ動かしている間は、入るいちばん近い所で止める。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// 「設備を変える」→ 欄が見える。種類の文は「自動（信号）」。止まれに変える → 交差点が変わり、Undo 1回で戻る
// 口2の横断歩道をなし → その口だけ。「すべての口」でなし → 全部、Undo 1回で戻る。混ざった値 → 混ざっている表示
// 灰色と理由: 上の3つの場合。段の数と順番は、どの種類でも同じ
// すべて自動に戻す → JunctionEdits が空。Esc → 欄が消える。道路を消して交差点がなくなる → 欄が消え、エラーなし
// 新しい版のデータ → 欄が使えない
// 「横断歩道を付ける」→ クリックした所に1つ。口の近く → 灰色。上で右クリック → 「横断歩道を消す」
// つかんで10 m動かす → 距離が10 m変わり、Undo 1回で戻る。口へ向けて動かす → 手前で止まる。動かす間、元のデータは変わらない
```

- [ ] **手順2: 失敗を確かめる** Unityのテスト → コンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** `dotnet test --nologo` とUnityのテスト → 失敗0
- [ ] **手順5: コミット** `交差点の設備を欄で変え、横断歩道を足せるように`

---

### Task 11: 見本のシーンと仕上げ

**ファイル:** `UnityProject/Assets/Tools/Editor/SampleSceneBuilder.cs`、`ScenePhotographer.cs`、`UnityProject/Assets/Scenes/RoadTypes.unity`、設計書、`road_standards.md`、`progress.md`、`CLAUDE.md`

- [ ] **手順1: 見本を足す** 今ある交差点の見本はそのまま使い、歩道のない2車線どうしの十字、大通りの途中の横断歩道、手で「止まれ」に変えた街×街を足す
- [ ] **手順2: 写真を撮って見る** 上からと、運転席の高さ（1.2 m）と、歩道の目の高さ（1.6 m）から。縞の向きと本数、停止線の側、文字の形と向き、縁石の下がり方、標識の向き、線の切れ端を確かめる。見つけた崩れは、再現するテストを書いてから直す
- [ ] **手順3: 全部を確かめる** `dotnet test --nologo`、Unityのテスト、`bash tools/check-meta.sh` → すべて成功
- [ ] **手順4: 資料を直す** 「設計書から変える所」と、作って変わった点を設計書に写す。`progress.md` に決まりと見送った点を書く。`CLAUDE.md` は100行以内に収める
- [ ] **手順5: コミット** `線と横断歩道の見本と資料を足す`
- [ ] **手順6: 全体をレビューする** 別のレビュー役が1回。重大なものと直したほうがよいものは、再現するテストを書いてから直す
- [ ] **手順7: Unityを操作して最低限の確認をする** 交わらせる、種類を変える、口を1つだけ変える、横断歩道を付けて動かして消す、Ctrl+Z
- [ ] **手順8: PRを作る** 操作感は、5つ目のPRのあとにまとめて見てもらう。今回ユーザーに頼むのは、次の3つだけ

  1. 横断歩道、停止線、「止まれ」の文字の見た目と場所。
  2. 自動で付く設備が、道路の組み合わせに合っていること。
  3. 自分のシーンを開いて、近い交差点が思わない所でまとまっていないこと。
