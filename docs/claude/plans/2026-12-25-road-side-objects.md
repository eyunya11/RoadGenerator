# 場所ごとの変更と道路に置く物 実装計画

> **実行するエージェントへ:** superpowers:subagent-driven-development または superpowers:executing-plans を使い、タスクごとに進める。進み具合は、各手順のチェックボックス（`- [ ]`）に記録する。

**目標:** 引いた道路の一部だけを「縁石なし」「中央線をオレンジに」などと変えられるようにする。街路樹と街灯を、道路に沿って並べられるようにする。

**仕組み:** 範囲（`Road.Ranges`）を形に反映する計算は、もうCoreにある。足りないのは、範囲を足す・直す・消す編集と、画面での操作。置く物は、並べる場所をCoreが計算し、Unity側がモデルの複製を置く。

**使うもの:** Unity 6000.3.16f1（UI Toolkit、`Handles`、`LODGroup`、プレハブ）、Unity Test Framework、C# 9.0

**設計書:** [2026-12-24-hand-drawn-road-design.md](../specs/2026-12-24-hand-drawn-road-design.md)。この計画は「作る順番」の5つ目「種類を作る画面」の後半を扱う。これが終わると、「手で引いた線から道路を作る」はすべてそろう。

**ここで作らないもの:**

- 高架とトンネルの立体の形。範囲で「高架」にすると、断面が変わるだけ。
- 枝道の口をよけること。今も縁石は枝道の口を横切っている。街路樹と街灯も同じで、口に立つことがある。交差点の段階でまとめて直す。それまでは、その場所を「街路樹なし」にすればよい。
- 中央分離帯に置く物、街灯を左右交互に置く並べ方、街路樹と街灯のほかの種類、木ごとの向きや大きさの違い、実際に光る明かり。
- 範囲を丸ごと動かす操作と、ほかの道路へのコピー。

## 全体の制約

- 名前空間とアセンブリ名は `RoadGenerator.Core`、`RoadGenerator.UnityRuntime`、`RoadGenerator.UnityEditorTools`。1ファイル1型、ファイル名は型名と同じ。privateフィールドは `_camelCase`。
- 置き場所は `Packages/com.eyunya11.roadgenerator/`（以下 `Pkg/`）。Coreのテストは `tests/RoadGenerator.Core.Tests/`、Unityのテストは `Pkg/Tests/Editor/`。
- Coreは .NET Standard 2.1 と C# 9.0。`UnityEngine` とNuGetパッケージに依存させない。`record` と `init` は使わない。
- 長さはメートル、座標は倍精度。左右は始点から終点を見た向き。範囲の距離は、道路の始点から中心線に沿って測る。
- 画面の文は日本語。CS2やMODの文章、画像、コードは使わない。モデルも自分で作る。
- メニューと一覧に出す名前は `DrawingText.InMenu` を通す。半角の「/」が階層の区切りになるため。
- ブランチは `feature/road-side-objects`。git worktreeは使わない。コミットメッセージは日本語。
- Unityのテストは、CLAUDE.mdのEditModeのコマンドをGit Bashから実行する。**先に、エディタで `UnityProject` を開いていないことを確かめる。開いていたら、閉じてもらう。勝手に終了させない。** 以下「Unityのテスト」と書く。
- ファイルを足したタスクでは、Unityのテストのあとにできた `.meta` も同じコミットに入れ、`bash tools/check-meta.sh` の終了コード0を確かめる。
- `UnityProject/ProjectSettings/URPProjectSettings.asset` はUnityが自動で書き換える。コミットに入れない。

## 画面

### 範囲を足す

道路を右クリックすると、メニューに「場所ごとの変更」が増える。クリックした所を真ん中にして、長さ10 mの範囲を足す。左右は、クリックした側に決まる。（提案）

```text
種類                ▸
場所ごとの変更        ▸  縁石なし（左）
左右を入れ替える          歩道なし（左）
ここで分ける             中央線を変える
道路を消す              車線の境界線を変える
                       外側線を変える（左）
                       地面・高架・トンネルを変える
                       街路樹を置く（左）
                       街灯を置く（左）
```

- 選んでも何も変わらない項目は灰色にする。例: 歩道のない側の「縁石なし」、中央線のない道の「中央線を変える」。
- 「地面・高架・トンネルを変える」はいつも選べる。付属の種類には高架専用の断面がなく、今は見た目が変わらないが、地形の段階で高架の形を作るときに使う。
- 「街路樹を置く」は、そこにもう街路樹があれば「街路樹をなくす」になる。
- 足した直後の中身は、中央線と境界線がオレンジの実線、外側線が「線なし」、地面・高架・トンネルが「高架」。どれも下の欄で変えられる。（提案）

### 範囲を直す

道路を1本だけ選ぶと（Shift＋クリックか右クリック）、その道路の範囲が線で見え、「道路を引く」の欄に一覧が出る。

```text
┌ 道路を引く ───────────────────┐
│ 道路 1本、点 0つ                │        ●━━━━━━━━● ← 両端をドラッグ
│ 場所ごとの変更   [足す ▼]        │   ═══╧════════╧═══════
│  ▶縁石なし 左 12.0〜22.0 m [消す] │        縁石なし（左） 10.0 m
│   中央線 40.0〜95.5 m     [消す] │   ─ ─ ─ ─ ─ ─ ─ ─ ─ ─
│  左右 [左▼]                     │   ════════════════════
│  始まり [12.0] 終わり [22.0]      │
└──────────────────────────────┘
```

| 操作 | 動き |
|---|---|
| 一覧の行をクリック | その範囲を選ぶ。両端に印が出る |
| 両端の印をドラッグ | 範囲を伸び縮みさせる。離すまでは仮の表示。Ctrlでゆっくり、Shiftで吸い付きなし、Escでやめる |
| 欄の数字や選択を変える | すぐに反映する。数字は、Enterを押すか欄を離れたとき |
| Delete | 範囲を選んでいれば、範囲だけを消す。道路は残る |
| 足す ▼ | 道路の真ん中に足す。左右は両側。右クリックしにくいときのため |

- 両端は、道路の端、同じ道路のほかの範囲の端に吸い付く。どれにも近くなければ0.5 m刻みに丸める。（提案）
- 範囲の長さは1 m以上。端どうしは入れ替わらず、1 m手前で止まる。1 mより短い道路では、道路全体になる。（提案）
- 道路を2本以上選んだときと、点を一緒に選んだときは、一覧を出さない。
- 1つの操作がCtrl+Zの1回で戻る。

### 置く物

「道路の種類」の画面で、断面の下に2行足す。地面・高架・トンネルの切り替えには関係なく、種類に1つずつ持つ。

```text
│ 街路樹 [✓]  左右 [両側▼]  端からの距離 [0.75]  間隔 [20]  │
│ 街灯   [ ]  左右 [両側▼]  端からの距離 [0.5]   間隔 [40]  │
```

| | 最初の値 | 根拠 |
|---|---|---|
| 街路樹の間隔 | 20 m | 埼玉県の設計基準「道路緑化工」の標準（[9章 9-2-4](https://www.pref.saitama.lg.jp/documents/175249/dourosekkei_9.pdf)） |
| 街路樹の距離 | 0.75 m | 縁石0.15 m＋植樹桝の幅1.2 mの半分（同 9-6-2） |
| 街灯の間隔 | 40 m | 国土交通省「LED道路・トンネル照明導入ガイドライン（案）」で連続照明を新しく作るときの基本（[PDF](https://www.mlit.go.jp/common/001087358.pdf)）。細い道では約20 m（[神戸市の基準](https://www.city.kobe.lg.jp/documents/2870/202001kijyun.pdf)） |
| 街灯の距離 | 0.5 m | （提案） |

最初の5種類では、どちらもオフ。数字の範囲は、距離0〜10 m、間隔1〜200 m。外れた数字は近いほうの端に直す。（提案）

## 並べ方の決まり（提案）

- **端:** 車道側から見て、歩道が始まる所。歩道がなければ、道路の外側の端。「端からの距離」は、そこから外へ測る。歩道のない田舎の道では、道路のすぐ外に立つ。
- **場所:** 始点から、間隔の半分の所に1つ目を置き、そこから間隔ごとに並べる。街路樹は10、30、50 m…、街灯は20、60、100 m…になり、最初の値では重ならない。終点側を延ばしても、ある物は動かない。道路を分けると、分けた先で数え直す。
- **向き:** まっすぐ上に立て、正面（モデルのZ軸）を車道へ向ける。坂でも傾けない。
- **地面・高架・トンネル:** 街路樹は地面だけ。街灯は地面と高架。トンネルにはどちらも置かない。
- **とがる角:** 内側で自分の道路の上に出る物は置かない。
- **範囲と種類:** 範囲の「あり・なし」が、種類のオンとオフより優先する。間隔と距離は種類のものを使う。重なったら、あとから足した範囲を使う。

## モデルの差し替え

材質と同じように、モデルの組のアセット（`RoadObjectSet`）を道路網が指す。街路樹と街灯に1つずつ、プレハブを入れる。付属の組を書き換えず、メニューの `Create/Road Generator/置く物のモデルの組` で作った組に差し替える。空の欄の物は置かない。

付属のモデルは三角形300枚以下の簡単な形。街路樹は高さ6 m、葉は地面から2.5 mより上で、幅2.4 m。街灯は高さ8 mで、腕が車道側へ1.5 m出る。（提案）当たり判定は幹と柱だけ。遠くて画面の高さの1 %より小さくなったら描かない。

この計画より前に作った道路網では、モデルの組が空になっている。画面で置く物をオンにしたときに、付属の組を入れる。

## 先に試して分かったこと（2026-12-25）

今のCoreのソースを、リポジトリの外の一時的なプログラムに読み込んで確かめた。Unityの動きは、一時的なプロジェクトで確かめた。

- **付属の種類と範囲:** 範囲を1〜6個、乱数で重ねた17,382通りで、メッシュのすき間も裏返りもなかった。
- **自分で作った種類と「縁石なし」:** 普通の並びの6,968通りのうち51通りで、縁石を下げる斜めの面の法線が裏を向いた。陰の付き方がおかしく見える。原因は `SectionLayout.AddSidewalk` で、縁石が下がりきった所の高さの差が、0でなく小数の誤差になり、その符号で向きが決まること。車道側（`roadSide`）と歩道側（`walkSide`）の両方で、差が1e-9以下なら相手の高さにそろえると、8,054通りで0になった。
- **すき間の検査:** `MeshAssert.IsClosed` は、側面の下の端を「中心より20 cm以上低い」と決めている。外側が中央分離帯の断面や、歩道の高さが15 cmの断面では、すき間がないのに失敗する。乱数の種類で使うときは、9 cmにする。
- **見送るすき間:** 歩道が車線と車線の間にある断面と、縁石の幅が0の「縁石なし」では、道路の端の切り口だけに細いすき間が残る。前からあるもので、目安でも知らせている並びなので、ここでは直さず `progress.md` に書く。
- **置く物の計算:** 1 kmで0.055 ms。角のきつい道路200本に27,058個を並べると、171個が自分の道路に近づきすぎ、うち140個は車道の上だった。上の「とがる角」の決まりは、`Plan.Nearest(位置).Gap` が、中心線からの距離より1 cm以上小さければ置かない、とすれば足りる。
- **置く速さ:** 当たり判定と `LODGroup` の付いたプレハブを、100個で約1.2 ms、400個で約5 ms。まとめて1つのメッシュにしなくても、目標（1 kmで50 ms）に収まる。
- **保存:** 親にだけ「保存しない」印を付ければ、複製した物はシーンのファイルに入らない。
- **古いデータ:** 前の版で保存したアセットを読むと、足した項目には、コードに書いた最初の値が入る。種類のアセットを作り直さなくても、街路樹20 m、街灯40 mになる。

## 見落としやすい点

どれも、担当するタスクの手順にテストを入れてある。

1. 範囲を選んでDeleteを押す: 範囲だけが消え、道路は残る（Task 4）。
2. 範囲を選んだまま、道路を逆向きにする、分ける、まとめる、Ctrl+Zを押す: 別の範囲を指さない（Task 1、4）。
3. 端をもう片方の端や道路の外まで引っぱる。1 mより短い道路に足す: 範囲が裏返ったり消えたりしない（Task 1）。
4. とがる角の内側: 街路樹が車道に立たない（Task 2）。
5. この計画より前に作った道路網と種類で、街路樹をオンにする: 何も出ないままにならない（Task 3、5）。

---

### Task 1: 範囲を足す・直す・消す計算（Core）

**ファイル:**

- 作成: `Pkg/Runtime/Core/Editing/RangeEditing.cs`、`RangeHandle.cs`
- 変更: `Section/SectionLayout.cs`、`Network/RoadNetworkEditor.cs`、`Editing/RoadSelection.cs`
- テスト: `RangeEditingTests.cs`、`RoadRangeTests.cs`、`RoadNetworkEditorTests.cs`、`RoadSelectionTests.cs`、`MeshAssert.cs`

**受け渡し:**

- 使う: `RoadShape`、`RoadIndex.Shape`、`RoadIndex.HalfWidth`、`Ray3`、`EditResult`、`EditError`
- 出す（`RoadNetworkEditor`）: `EditResult AddRange(int roadId, RoadRange range)`、`EditResult ChangeRange(int roadId, int index, RoadRange range)`、`EditResult RemoveRange(int roadId, int index)`。範囲は写して入れ、0から道路の長さまでに切る。足した範囲は `Ranges` の最後に入る
- 出す（`static class RangeEditing`）:
  - `const double ShortestLength = 1`、`const double NewLength = 10`
  - `RoadRange CreateAt(RoadShape shape, double distance, RangeKind kind, RoadSide side)`
  - `RoadSide SideAt(RoadShape shape, Vec3 position)`: 左か右
  - `bool CanChange(RoadSection section, RangeKind kind, RoadSide side)`: その断面で、見た目が変わるか
  - `IReadOnlyList<RangeHandle> HandlesOf(RoadIndex index, RoadSelection selection)`: 選んだ範囲の両端。選んでいなければ空
  - `double DistanceAt(RoadShape shape, double offset, Ray3 ray)`: 中心線から左へ `offset` 離れた線の上で、光線にいちばん近い所の距離。1 mおきに調べてから、その前後を細かく探す。坂やヘアピンでもずれないように、高さ一定の面は使わない
  - `double MoveTo(RoadShape shape, Road road, int index, bool isStart, double distance, double reach, bool isFree)`: 吸い付き、丸め、長さの下限を当てはめた距離
- 出す（`sealed class RangeHandle`）: `int RoadId`、`int Index`、`bool IsStart`、`double Offset`、`Vec3 Position`。`Offset` は、左なら `HalfWidth`、右ならその負の数、両側なら0
- 変える（`RoadSelection`）: `int RangeIndex`（選んでいなければ -1）、`void SelectRange(RoadNetwork network, int roadId, int index)`（その道路だけを選び、範囲も選ぶ）。選んだ道路か点が変わるか、`Prune` で範囲の数が変わっていれば、-1に戻る

- [ ] **手順1: 失敗するテストを書く**

```csharp
// RoadRangeTests: 普通の並び（歩道・側溝・路肩の有無、車線1〜4本、分離帯の有無）を固定した種の乱数で300通り作り、
//   縁石なし・歩道なしを1つ入れる → IsValid と IsClosed が通る。車線3.65と歩道3.8、右の27.18〜33.95 mが縁石なし → 法線が裏を向かない
// AddRange: 20〜40 → Rangesの最後に入り、ChangedRoadIdsはその道路だけ。渡した範囲をあとで書き換えても変わらない
//   -5〜30（長さ100） → 0〜30。NaN → NotFinite。40〜40、120〜130 → TooShort。ない道路 → NotFound。断ったら何も変わらない
// ChangeRange、RemoveRange: 真ん中の1つだけが変わり、ほかの順番は同じ。範囲外の番号 → NotFound
// CreateAt: 長さ100の50 m → 45〜55。2 m → 0〜10。99 m → 90〜100。長さ6の道路 → 0〜6
// SideAt: 中心より左の点 → Left。右 → Right。曲がった道路でも同じ
// CanChange: 地面・高架・トンネルと置く物 → いつも true。街の2車線 → 縁石、歩道、中央線、外側線が true、境界線が false。田舎の2車線 → 縁石と歩道が false
//   住宅街の道 → 中央線も境界線も false。左だけ歩道 → 縁石は Left と Both が true、Right が false。都会の大通り → 境界線が true、中央線が false
// DistanceAt: 真上からの光線 → その距離（誤差1 cm）。傾き10 %の坂を斜め45度から見る → 誤差1 cm。ヘアピンの片側を指す → 反対側へ飛ばない
// MoveTo: 12.3 → 12.5。isFree → 12.3。ほかの範囲の端が33.3で、33.0へ（reach 1） → 33.3。99.6へ（長さ100） → ちょうど100
//   20〜40の始まりを50へ → 39。終わりを5へ → 21。長さ0.8の道路 → 0と0.8のまま
// HandlesOf: 左の範囲 → 2つとも道路の左の端の上。両側 → 中心線の上。道路の終わりを超える範囲 → 終わりの上
// RoadSelection: SelectRangeのあと、別の道路を足す、点を足す、Clear → -1。Pruneで範囲の数が同じ → 残る。違う → -1
//   Reverseのあと → 同じ番号のまま、逆向きになった同じ範囲を指す
```

- [ ] **手順2: 失敗を確かめる** `dotnet test` → 法線のテストは「法線が裏を向いている」、ほかは `RangeEditing` などがないというコンパイルエラー
- [ ] **手順3: 書く** `SectionLayout` は「先に試して分かったこと」のとおり2か所をそろえる
- [ ] **手順4: 成功を確かめる** `dotnet test` → 失敗0
- [ ] **手順5: コミット** 2つに分ける。`縁石を下げきった所で、面の向きが裏返る不具合を直す` と `道路の一部だけを変える範囲の、足し方と直し方の計算を追加`

---

### Task 2: 道路に置く物の計算（Core）

**ファイル:**

- 作成: `Pkg/Runtime/Core/Objects/RoadObjectKind.cs`、`RoadObjectRow.cs`、`PlacedObject.cs`、`RoadObjectPlacer.cs`
- 変更: `Types/RoadType.cs`、`Types/RoadTypeChecker.cs`、`Types/RoadTypeNoteKind.cs`、`Network/RangeKind.cs`、`RoadRange.cs`、`RoadNetwork.cs`、`RoadNetworkEditor.cs`、`RoadNetworkDiff.cs`、`Mesh/MeshQuality.cs`、`Section/SectionPlan.cs`、`Section/SectionPiece.cs`
- テスト: `RoadObjectPlacerTests.cs`、`RoadTypeCheckerTests.cs`、`RoadNetworkEditorTests.cs`、`RoadNetworkDiffTests.cs`

**受け渡し:**

- 使う: Task 1の `AddRange`
- 出す: `enum RoadObjectKind { StreetTree, StreetLight }`
- 出す: `[Serializable] class RoadObjectRow { bool IsOn; RoadSide Side; double EdgeDistance; double Spacing; RoadObjectRow Clone(); }`
- 出す: `static IReadOnlyList<PlacedObject> RoadObjectPlacer.Place(RoadShape shape, RoadType type, IReadOnlyList<RoadRange> ranges, MeshQuality quality)`。種類、左右、距離の順に並び、同じ入力なら同じ結果
- 出す: `readonly struct PlacedObject { RoadObjectKind Kind; RoadSide Side; double Distance; Vec3 Position; Vec2 ToRoad; }`。`Position` は道路網から見た位置。`ToRoad` は車道への向きで、長さ1
- 変える: `RoadType.StreetTree`、`RoadType.StreetLight`（最初の値は上の表）、`RoadObjectRow RowFor(RoadObjectKind kind)`。`Clone` に入れ、`IsSymmetric` は `Side` が `Both` でない行があれば false。`IsValid` には入れない
- 変える: `RangeKind.Objects`（最後に足す）、`RoadRange.Object`（`RoadObjectKind`）、`RoadRange.IsOn`。`RoadNetworkDiff` でも比べる
- 変える: `RoadNetwork.CurrentVersion = 3`。`Objects` の範囲が1つでもあるときだけ `Version` を3に上げる。前の版のツールは、知らない範囲を消さずに編集を止められる
- 変える: `MeshQuality.Objects`（最初は true。`Realistic` と `Simple` も true）
- 変える: `RoadTypeChecker.Check(RoadType type, RoadForm form)` を足し、断面の目安に `RoadTypeNoteKind.SidewalkForTrees` を加える。地面で、街路樹がオンの側に3.5 m未満の歩道があるとき（構造令11条、2.0＋1.5 m）

高さは、その距離の断面の表面。道路の外に立つ物は、外側の端の表面の高さにする。間隔が1 m未満か数値でない行は、置かない。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// 付属の5種類 → 0個。街の2車線で街路樹をオン、長さ100 → 左右に5個ずつ、10、30、50、70、90 m
//   位置は中心から 3.5 + 0.75 = 4.25 m、高さは歩道の表面、ToRoad は中心線へ直角
// 街灯もオン → 20、60 m。どの街路樹とも5 m以上離れている。Side = Left → 左だけ
// 田舎の2車線 → 道路の外側の端から0.75 m外。高さは端の表面
// 歩道なしの範囲の中 → 端が道路の外側の端に変わる
// 範囲: 25〜55が街路樹なし → 10、70、90だけ。オフの種類で25〜55があり（左） → 左の30、50だけ
//   ありとなしが重なる → あとから足したほう
// 高架の範囲 → 街路樹なし、街灯あり。トンネル → どちらもなし
// とがる角を乱数で50本（種は固定） → どの物も、中心線からの距離が決めた値より1 cm以上短くない
// 終点を延ばす → 元の物の位置が同じ。同じ入力で2回 → 同じ。quality.Objects = false → 0個
// 間隔0、NaN、負の数 → 0個で、止まらない。長さ5の道路 → 0個
// Version: Objectsの範囲を足す → 3。縁石なしだけ → 1のまま。DiffはObjectかIsOnだけの違いも見つける
// Clone、IsSymmetric: 写しを直しても元が変わらない。街灯が左だけ → 左右が違う種類
// Check: 街の2車線（歩道2.0）で街路樹をオン → SidewalkForTrees。歩道3.5 → なし。街路樹が左だけで右だけ狭い → なし。高架 → なし
// Reverse → 範囲の街路樹なしが、見えている同じ側と場所に残る
```

- [ ] **手順2: 失敗を確かめる** `dotnet test` → `RoadObjectPlacer` などがないというコンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** `dotnet test` → 失敗0
- [ ] **手順5: コミット** `街路樹と街灯を、道路に沿って並べる計算を追加`

---

### Task 3: モデルと表示（Unity）

**ファイル:**

- 作成: `Pkg/Runtime/Unity/RoadObjectSet.cs`、`Pkg/Runtime/Unity/Standard/RoadObjectSet.asset`、`Standard/Objects/`（`StreetTree.prefab`、`StreetLight.prefab`、メッシュ、材質）
- 変更: `Runtime/Unity/RoadNetworkComponent.cs`、`RoadView.cs`、`Editor/RoadNetworkMenu.cs`、`Editor/RoadNetworkComponentEditor.cs`、`UnityProject/Assets/Tools/Editor/StandardAssetBuilder.cs`、`SampleSceneBuilder.cs`、`ScenePhotographer.cs`、`Standard/Types/*.asset`（作り直し）
- テスト: `RoadObjectDisplayTests.cs`、`RoadAssetTests.cs`、`RoadEditorToolsTests.cs`

**受け渡し:**

- 使う: `RoadObjectPlacer.Place`、`PlacedObject`、`MeshQuality.Objects`
- 出す: `sealed class RoadObjectSet : ScriptableObject`。`GameObject For(RoadObjectKind kind)`。変わったら `RoadNetworkComponent.MarkAllDirty()`
- 出す: `RoadNetworkComponent.Objects`（`RoadObjectSet`）。`Settings` にも入れる
- 出す: `internal static void RoadNetworkMenu.FillObjects(RoadNetworkComponent component)`。空のときだけ付属の組を入れる。`Undo.RecordObject` は呼ぶ側がする

複製は、道路1本分の表示（`RoadView`）の下に置き、道路と同じ隠す印とレイヤーを、中の部品すべてに付ける。当たり判定がオフのとき（道路網か、その道路か、仮の表示）は、複製の `Collider` を切る。種類が見つからない道路には置かない。プレハブの元の大きさと向きは残し、その上に車道への向きをかける。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// 街路樹をオンにした種類の100 mの道路 → 複製が10個。位置はPlaceの結果と同じ（1 mm）。正面が車道を向く
// 道路網を動かして回す → 一緒に動く。道路を消す、オフにする → 0個。範囲で1か所なくす → その道路だけが作り直される
// 当たり判定: オン → 幹にだけ当たる。RoadNetworkComponent.IsRoad(幹) が true。道路網でオフ、道路でオフ、仮の表示 → 当たらない
// 組が空、欄が片方だけ空 → 例外が出ず、ある物だけ置く。組の欄を替える → 次の更新で替わる。画質の「置く物」を切る → 0個
// シーンを保存して開く → ファイルにモデルの名前が入らず、開くと出る。複製した道路網と、プレハブにした道路網 → 二重に出ない
// 引いている途中の仮の表示 → 街路樹も出る。EndPreview → 残らない
// メニューで作った道路網 → 付属の組が入っている。FillObjects: 空 → 付属。自分の組 → 変わらない
// 付属のアセット: 2つともプレハブがあり、三角形300枚以下、LODGroup付き。街路樹の葉は高さ2.5 mより上。種類のアセットはStandardRoadTypesと同じ
```

- [ ] **手順2: 失敗を確かめる** Unityのテスト → `RoadObjectSet` がないというコンパイルエラー
- [ ] **手順3: 書く** 付属のモデルは `StandardAssetBuilder.Build` で作る。設定画面には「置く物のモデル」と、画質の「置く物」を足す
- [ ] **手順4: 成功を確かめる** Unityのテスト → 失敗0
- [ ] **手順5: 見た目と速さを確かめる** 見本のシーンに、街路樹と街灯のある大通りを1本足す。写真を、道路の上、歩道、遠くの3か所から撮って見る。1 kmで両側に街路樹と街灯を置いた道路の作り直しが、置かないときより5 ms以上遅くならないこと
- [ ] **手順6: コミット** `街路樹と街灯のモデルを作り、道路に並べて表示`

---

### Task 4: 範囲を画面で直す操作（Unity）

**ファイル:**

- 作成: `Pkg/Editor/Editing/IGrabber.cs`、`RangeGrabber.cs`、`RangePanel.cs`、`RangeText.cs`
- 変更: `Editor/Drawing/RoadDrawingTool.cs`、`RoadDrawingOverlay.cs`、`Editor/Editing/RoadGrabber.cs`、`RoadMenu.cs`、`EditingGuides.cs`、`UnityProject/Assets/Tools/Editor/ScenePhotographer.cs`
- テスト: `RoadRangeToolTests.cs`、`RoadMenuTests.cs`、`RoadDrawingOverlayTests.cs`

**受け渡し:**

- 使う: Task 1の `RangeEditing`、`RoadSelection.SelectRange`、`RoadNetworkEditor` の3つの編集。Task 2の `RangeKind.Objects`。Task 3の `FillObjects`
- 出す: `internal interface IGrabber { bool IsGrabbing { get; } EditPreview Preview { get; } void Move(Vector2 mouse, bool isFree, bool isSlow); void Move(bool isFree, bool isSlow); void Refresh(); void Drop(); void Cancel(); }`。`RoadGrabber` と `RangeGrabber` が実装し、道具は、押した所に合うほうを使う
- 出す: `RangePanel.Create(Func<RoadDrawingTool> findTool)`（`SelectionPanel` のすぐ下に置く）
- 出す: `static class RangeText`。`string Name(RoadRange range)`（「縁石なし（左）」など）、`string Label(RoadRange range)`（名前と長さ）

`RoadGrip` と `GripKind` には足さない。`>= GripKind.FreeStart` などの比べ方がいくつもあり、別の意味の印を混ぜると誤って動くため。両端の印は、道路の端や角の印より先につかむ。印を出すのは選んだ範囲だけで、ほかの範囲は線だけにする。

足したあとは、足した範囲を選ぶ。置く物を足すときは、同じCtrl+Zの中で `FillObjects` も呼ぶ。角の印と、細かく直したカーブの上では、右クリックのメニューに「場所ごとの変更」を出さない。その場所には、欄の「足す」を使う。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// メニュー: 左の歩道の上を右クリックして「縁石なし（左）」→ その前後5 mの範囲ができ、選ばれ、メッシュの縁石が下がる。Undo 1回で消える
//   田舎の2車線 → 縁石なしと歩道なしが灰色。街路樹がある所 → 「街路樹をなくす」。名前に半角の「/」が入らない
//   組が空の道路網で「街路樹を置く」→ 木が出る。Undo 1回で、範囲も組も戻る
// ドラッグ: 終わりの印を10 m先へ → 離すまでデータは同じで、仮の表示だけが変わる。離すと伸び、Undo 1回で戻る
//   Esc → 元のまま。Shift → 丸めない。Ctrl → 1/8の速さ。もう片方の端を超えて引く → 1 m残って止まる
//   印が道路の角の印と重なっている → 範囲の端が動き、道路の形は変わらない
// Delete: 範囲を選んでいる → 範囲だけが消え、道路は残る。続けて押す → 道路が消える
// 選択: Undoで範囲の数が変わる、別の道路を選ぶ、道路を分ける → 印が消え、例外が出ない
//   範囲を選んで「左右を入れ替える」→ 印が、見えている同じ範囲に残る
// 欄: 道路を1本選ぶ → 範囲が道路の始まりに近い順に並ぶ。2本、または点も選ぶ → 出ない
//   行をクリック → 印が出る。始まりを30に → 動く。始まりを終わりより先に → 1 m手前。数字でない → 元のまま
//   中央線の範囲 → 線の種類と色。地面・高架・トンネルの範囲 → その3つ。置く物 → ありとなし。合わない欄は出ない
//   入力している途中 → 200 msごとの更新で文字が消えない。「足す」→ 道路の真ん中に入る
// 新しい版の道路網 → 足す、直す、消すのどれもできず、例外も出ない
// 坂の見本を見ている間に行をクリック → 見本が終わる
```

- [ ] **手順2: 失敗を確かめる** Unityのテスト → `RangePanel` がないというコンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** Unityのテスト → 失敗0
- [ ] **手順5: 見た目を確かめる** 範囲を選んだ道路、オレンジの中央線、縁石なしの両端、欄の写真を撮って見る
- [ ] **手順6: コミット** `道路の一部だけを、画面の上で変えられるように`

---

### Task 5: 種類の画面に置く物の欄を足す（Unity）

**ファイル:**

- 作成: `Pkg/Editor/Types/ObjectPanel.cs`
- 変更: `Pkg/Editor/Types/RoadTypeWindow.cs`、`RoadTypeText.cs`、`UnityProject/Assets/Tools/Editor/ScenePhotographer.cs`
- テスト: `RoadTypeWindowTests.cs`

**受け渡し:**

- 使う: `RoadType.RowFor`、`RoadTypeChecker.Check(RoadType, RoadForm)`、`RoadTypeStore.Change`、`RoadNetworkMenu.FillObjects`
- 出す: `sealed class ObjectPanel : VisualElement`。`ObjectPanel(RoadObjectKind kind, Action<string, Func<RoadObjectRow, bool>> change)`、`void Show(RoadObjectRow row)`

オンにしたときは、画面の相手の道路網で組が空なら、同じCtrl+Zの中で付属の組を入れる。オフの間も、ほかの欄は使える。範囲で「あり」にした所が、その間隔と距離を使うため。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// 自分の種類で街路樹をオン → 引いてある道路に木が出る。Undo 1回で消える。付属の種類 → 欄が使えない
// 組が空の道路網 → オンにすると付属の組が入り、木が出る。Undo 1回で、両方戻る
// 間隔を10に → 本数が増える。0 → 1。1000 → 200。数字でない → 元のまま。距離 -1 → 0
// 左右を「左」→ 左だけ。右クリックの「左右を入れ替える」が使えるようになる
// 街路樹がオフで、範囲だけ「あり」の道路 → 間隔を変えると、その範囲の木が変わる
// 歩道2.0の種類でオン → 目安に「街路樹を置く歩道は3.5 m以上」。高架に切り替える → その目安が消える
// 前の版の種類のアセット（置く物の項目がないファイル）を読む → 20 mと40 m、どちらもオフ
// 種類をコピー → 置く物の設定も写る
```

- [ ] **手順2: 失敗を確かめる** Unityのテスト → `ObjectPanel` がないというコンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** Unityのテスト → 失敗0
- [ ] **手順5: 見た目を確かめる** 画面の写真を撮り、2行が620 pxの幅に収まることを見る
- [ ] **手順6: コミット** `道路の種類の画面で、街路樹と街灯を決められるように`

---

### Task 6: 仕上げ

**ファイル:** `docs/claude/progress.md`、`CLAUDE.md`、`docs/claude/road_standards.md`、`docs/claude/specs/2026-12-24-hand-drawn-road-design.md`

- [ ] **手順1: 全部を確かめる** `dotnet test`、Unityのテスト、`bash tools/check-meta.sh` → すべて成功
- [ ] **手順2: 資料を直す** `road_standards.md` に、街路樹と街灯の間隔と出典を足す。設計書に、範囲の操作と並べ方の決まりを写す。`progress.md` に、使い方の決まりと見送った点（切り口のすき間、枝道の口に立つ木）を書き、次の候補を並べる。`CLAUDE.md` は100行以内に収める
- [ ] **手順3: コミット** `場所ごとの変更と道路に置く物の資料を更新`
- [ ] **手順4: 全体をレビューする** 別のレビュー役が1回。重大なものと直したほうがよいものは、再現するテストを書いてから直す
- [ ] **手順5: PRを作る** ユーザーに、次の6つの確認を頼む

  1. 右クリックで範囲を足し、両端を動かす流れが分かりやすいこと。長さ10 mから始まるのがちょうどよいこと。
  2. 吸い付きと0.5 m刻みが、邪魔にならないこと。
  3. 縁石を下げた所、オレンジの中央線、歩道をなくした所の見た目。
  4. 街路樹と街灯の大きさ、間隔、立つ場所。
  5. 自分のプレハブに差し替えられること。
  6. 街路樹のある長い道路を直しても、重くならないこと。
