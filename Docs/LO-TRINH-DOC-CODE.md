# Lộ trình đọc code Taskbar Monster

Mục tiêu: đọc hết 50 file (~10.500 dòng) theo thứ tự có ý nghĩa, mỗi chặng học thêm
một nhóm kỹ thuật C# / Unity. Không đọc theo thứ tự alphabet, không đọc theo thư mục —
đọc theo **luồng dữ liệu**.

---

## 0. Bản đồ kiến trúc (đọc trước khi mở file nào)

Dự án chia 4 tầng, phụ thuộc chỉ đi theo **một chiều**:

```
          Platform/                    Core/
    (nói chuyện với Windows)     (luật chơi, không biết Unity)
       Win32, WindowService            GameSim, Model, Balance
       InputBridge, TrayIcon           Species, Personality
       FramePacer, PixelGrid                   ▲
              ▲                                │
              └──────────┐          ┌──────────┘
                     Bootstrap/GameController
                   (keo dán: gọi Tick, phát sự kiện)
                              │
                              ▼
                           View/
            (vẽ pixel art, đọc chuột, không chứa luật chơi)
              PetView, HomeView, UiCanvas, các *Panel
                              │
                              ▼
                       Persistence/SaveService
```

**Điều quan trọng nhất của dự án này**, và cũng là bài học kiến trúc lớn nhất:
`Assets/_Game/Core/Game.Core.asmdef` có `"noEngineReferences": true`.

Nghĩa là **tầng Core không được phép `using UnityEngine`**. Compiler sẽ chặn nếu bạn
thử. Hệ quả:

- Toàn bộ luật chơi là C# thuần → test được bằng NUnit trong vài milli-giây, không cần
  mở Unity, không cần tạo GameObject.
- Core không biết "frame" là gì; nó chỉ nhận `Tick(float dt)`. Muốn tua nhanh thời gian
  thì gọi `Tick` với `dt` lớn hơn — không cần sửa gì.
- View bị buộc phải "ngu": nó chỉ được đọc trạng thái và vẽ. Không có chỗ nào trong
  `PetView.cs` quyết định con thú đi đâu.

Đây là mô hình **simulation core + render shell**, rất phổ biến trong game indie. Nếu bạn
nắm được một ý duy nhất từ dự án này, hãy nắm ý này.

### Luồng một frame

```
Unity gọi Update()
 → InputBridge đọc chuột toàn cục (qua Win32, không qua Input System)
 → GameController.Update: Sim.Tick(dt * timeScale)
      → Core cập nhật nhu cầu, hành vi, vật lý bóng, nhiệm vụ…
      → Core đẩy SimEvent vào danh sách Events (không gọi View!)
 → GameController.DispatchEvents: đọc Events, gọi View + SoundFx
 → PetView.Update / HomeView.Update: đọc trạng thái, vẽ sprite
 → HitRegistry: con trỏ có nằm trên vùng "đặc" nào không?
 → WindowService: nếu không → bật click-xuyên-qua
 → FramePacer: frame sau nên chạy nhanh hay chậm?
```

---

## Chặng 1 — Dữ liệu và hằng số (≈ 330 dòng, dễ)

| Thứ tự | File | Dòng |
|---|---|---|
| 1 | `Core/Model.cs` | 197 |
| 2 | `Core/Balance.cs` | 74 |
| 3 | `Core/Names.cs` | 62 |

**Vì sao bắt đầu ở đây:** `Model.cs` là *toàn bộ* trạng thái game. Đọc hết file này là
bạn biết game lưu những gì. Mọi file khác chỉ là hàm biến đổi các field này.

### Giải thích: tại sao `Model.cs` toàn field public, không property?

Dòng 6–7 của file có ghi lý do, nhưng đáng nói kỹ:

```csharp
[Serializable]
public class PetData
{
    public float hunger = 80f;   // field public, không phải property
    public List<Counter> counters = new List<Counter>();
}
```

Bình thường C# dạy bạn dùng property (`public float Hunger { get; set; }`). Ở đây **cố ý
không dùng**, vì save game đi qua `JsonUtility` của Unity, mà `JsonUtility` có giới hạn:

- Chỉ đọc/ghi **field**, bỏ qua property.
- Chỉ nhận field `public` (hoặc `[SerializeField] private`).
- **Không hỗ trợ `Dictionary`** — đó là lý do có class `Counter { key, value }` và
  `List<Counter>` thay vì `Dictionary<string,int>`.
- Không hỗ trợ `null` cho string khi round-trip (thành `""`).

Nên mới có cặp hàm thủ công ở dòng 65–80:

```csharp
public int GetCounter(string key)        // O(n) duyệt list
public void AddCounter(string key, int delta = 1)
```

Chậm hơn `Dictionary` nhưng n ≤ vài chục, và đổi lại save là file JSON người đọc được.
**Bài học:** ràng buộc của serializer quyết định hình dạng data model. Đây là
trade-off thật, không phải code dở.

### Giải thích: `Balance.cs` — tách "số" khỏi "logic"

Cả file chỉ có `public const float`:

```csharp
public const float HungerPerHour = 10f;
public const float EatSeconds = 300f;
```

Chú ý đơn vị nằm trong **tên biến**: `PerHour`, `Seconds`. Trong `GameSim.TickNeeds`:

```csharp
float h = dt / 3600f;                        // đổi giây → giờ
p.hunger -= Balance.HungerPerHour * h * Sp(p).HungerMul;
```

Quy ước "tốc độ ghi theo giờ, dt theo giây, đổi một lần đầu hàm" làm toàn bộ file dễ
soát. Khi bạn tự viết game, đặt tên hằng số kèm đơn vị là cách rẻ nhất để không bao giờ
nhân/chia sai 60.

### Tự kiểm tra
1. Nếu thêm field `public int treats;` vào `PetData`, save cũ (chưa có field đó) load lên
   sẽ ra giá trị gì? Vì sao không cần viết code migration?
2. `HomeData.DefaultBowlX` là `const` còn `bowlX` là field thường. Vì sao phải có cả hai?
3. `SaveData.CurrentVersion = 2`. Tìm xem con số này được dùng ở đâu (gợi ý: chặng 6).

### Bài tập
Thêm một nhu cầu mới `thirst` (khát): field trong `PetData`, hằng `ThirstPerHour` trong
`Balance`. Chưa cần dùng — chỉ để thấy việc thêm trạng thái vào save tốn mấy dòng.

---

## Chặng 2 — Dữ liệu cấu hình: loài và tính cách (≈ 230 dòng, dễ–vừa)

| Thứ tự | File | Dòng |
|---|---|---|
| 4 | `Core/Species.cs` | 132 |
| 5 | `Core/Personality.cs` | 101 |

Hai file này là **data-driven design**: thay vì `if (speciesId == "cat") ...` rải khắp
code, mọi khác biệt giữa các loài được gom thành các **hệ số nhân**.

```csharp
public sealed class SpeciesData
{
    public float HungerMul = 1f;        // mèo đói nhanh hơn → 1.2f
    public float SleepMul = 1f;
    public float BallWeight = 1f, PinwheelWeight = 1f, MillWeight = 1f;
}
```

Rồi ở `GameSim.Species.cs`:

```csharp
static SpeciesData Sp(PetData p) => SpeciesCatalog.Get(p.speciesId);
```

Thêm loài thứ 5 = thêm một `new SpeciesData { ... }` vào `SpeciesCatalog.All`, **không
sửa một dòng logic nào**. Hãy thử đếm xem có bao nhiêu chỗ trong `GameSim` phải sửa nếu
làm theo kiểu `switch (speciesId)`.

### Giải thích: `readonly struct` và khi nào nên dùng struct

```csharp
public readonly struct StatBlock
{
    public readonly int Strength, Defense, Speed;
}
```

`StatBlock` là struct vì: nhỏ (12 byte), bất biến, không có danh tính riêng — hai
`StatBlock` cùng số thì là một. Còn `SpeciesData` là `class` vì to và được **chia sẻ**
(mọi con slime trỏ về cùng một object `SpeciesCatalog.Slime`, không copy).

Quy tắc thực dụng: struct khi ≤ 16–24 byte, bất biến, và là "giá trị" (Vector2, màu,
toạ độ). Class cho mọi thứ còn lại.

### Giải thích: tuple có tên trong mảng khởi tạo

`Personality.cs` dòng 16:

```csharp
public (EmoteKind kind, float weight)[] Emotes =
    { (EmoteKind.Yawn, 1f), (EmoteKind.LookAround, 1f) };
```

Tuple có tên field — gọn hơn tạo một class `EmoteWeight` chỉ để chứa 2 giá trị. Dùng khi
cấu trúc đó không "đi xa" khỏi chỗ khai báo. Nếu nó bắt đầu được truyền qua nhiều hàm,
hãy đổi thành struct/class có tên.

### Giải thích: bảng tương thích 2 chiều

```csharp
static readonly int[,] Compat = { ... };   // mảng 2 chiều thật, không phải int[][]
public static int Compatibility(string a, string b)
```

`int[,]` là mảng chữ nhật (một block bộ nhớ liền). `int[][]` là mảng-của-mảng (jagged).
Ở đây ma trận 5×5 cố định nên `int[,]` vừa nhanh hơn vừa diễn đạt đúng ý.

### Tự kiểm tra
1. `PersonalityCatalog.Get("khong-ton-tai")` trả về gì? (xem dòng 70) Vì sao không throw?
2. `BathPref.ByPersonality` — tại sao cần enum 3 giá trị thay vì `bool LovesBath`?

---

## Chặng 3 — Trái tim của game: GameSim (≈ 1.980 dòng, khó — dành 40% thời gian ở đây)

Đọc theo thứ tự này, **không** đọc `GameSim.cs` một lượt từ đầu đến cuối:

| Thứ tự | File | Dòng | Đọc gì |
|---|---|---|---|
| 6 | `Core/GameSim.cs` dòng 1–155 | | enum, `SimEvent`, `PetRuntime`, constructor |
| 7 | `Core/GameSim.cs` dòng 156–240 | | `Tick`, `TickPet`, `TickNeeds` |
| 8 | `Core/GameSim.cs` dòng 241–560 | | `TickBehaviour` — máy trạng thái |
| 9 | `Core/GameSim.cs` dòng 560–969 | | hàm kết thúc hành động + API cho View |
| 10 | `Core/GameSim.Ball.cs` | 65 | vật lý đơn giản nhất, đọc để lấy nhịp |
| 11 | `Core/GameSim.Species.cs` | 112 | tiến hoá, Alpha, lệnh debug |
| 12 | `Core/GameSim.Toys.cs` | 287 | đồ chơi + máng ăn thứ hai |
| 13 | `Core/GameSim.Social.cs` | 308 | quan hệ giữa các con |
| 14 | `Core/GameSim.Meta.cs` | 243 | nhiệm vụ ngày, sổ tay, hồ sơ |

### Giải thích: `partial class` — vì sao chia 6 file?

```csharp
// trong cả 6 file:
public sealed partial class GameSim { ... }
```

Compiler ghép tất cả thành **một class duy nhất**. Không có cơ chế gì ẩn ở đây — `private`
field khai trong `GameSim.cs` dùng được thẳng trong `GameSim.Social.cs`.

Vì sao làm vậy thay vì 6 class riêng? Vì các hệ thống này **chia sẻ trạng thái chặt chẽ**:
hành vi xã hội cần đọc `rt.Action`, `p.energy`, `rng`, `Events`. Tách thành 6 class thì
phải truyền 10 tham số hoặc mở `internal` khắp nơi. `partial` cho bạn **file nhỏ mà không
phải thiết kế interface giả tạo**.

Nhược điểm thật: không có "biên giới" nào được compiler bảo vệ giữa các phần. Khi
`GameSim` vượt ~3.000 dòng, đó là tín hiệu nên tách thật (ví dụ `SocialSystem` nhận
`GameSim` qua constructor). Hiện tại ~2.000 dòng nên vẫn ổn.

### Giải thích: tách `PetData` và `PetRuntime` — điểm thiết kế đẹp nhất của dự án

```csharp
[Serializable] public class PetData      // ĐƯỢC LƯU: hunger, x, stage…
public sealed class PetRuntime           // KHÔNG lưu: Action, Timer, TargetX, PartnerId…
```

`runtimes` là `Dictionary<string, PetRuntime>` trong `GameSim`, dựng lại từ đầu mỗi lần
mở game:

```csharp
public PetRuntime Runtime(PetData p)
{
    if (runtimes.TryGetValue(p.id, out var rt)) return rt;
    rt = new PetRuntime { HealthBand = HealthBandOf(p.health) };
    if (p.dead) rt.Action = PetAction.Dead;
    runtimes[p.id] = rt;
    if (p.asleep && !p.dead) GoToSleep(p, rt);   // khôi phục trạng thái "mềm"
    return rt;
}
```

Lợi ích cụ thể:

1. **Save nhỏ và bền.** Save chỉ chứa thứ *có ý nghĩa lâu dài*. Bạn đổi tên
   `PetAction.Socialize` thành `FindFriend` → save cũ vẫn load được, vì enum đó chưa bao
   giờ nằm trong file.
2. **Không có trạng thái "nửa vời".** Nếu lưu `Action = Eat, Timer = 3.2` rồi load lại
   khi bát đã bị xoá → bug. Ở đây load lên con thú luôn bắt đầu từ `Idle` và `Think()` lại.
3. **Dictionary dùng được.** `runtimes` không bị `JsonUtility` ràng buộc nên thoải mái
   dùng `Dictionary`.

Chú ý dòng cuối: `p.asleep` **được** lưu (đó là sự thật kéo dài), nhưng `rt.Timer` của
giấc ngủ thì không — mở game lên thú ngủ nốt một giấc mới. Phân biệt được "sự thật kéo
dài" và "chi tiết tạm thời" là kỹ năng cốt lõi khi thiết kế save game.

### Giải thích: `Tick` và thứ tự cập nhật

```csharp
public void Tick(float dt)
{
    if (dt <= 0f) return;
    Data.playSeconds += dt;
    if (relationsDirty) EnsureRelations();    // sửa dữ liệu trước
    if (recordsDirty) EnsureRecords();
    UpdateBowlCapacity();
    TickQuests(dt);
    TickBall(dt);                             // thế giới trước
    TickToys(dt);
    TickRelations(dt);
    for (int i = 0; i < Data.pets.Count; i++) TickPet(Data.pets[i], dt);  // thú sau
}
```

Thứ tự này **không tuỳ ý**. Thế giới (bóng, đồ chơi) cập nhật trước thú, nên trong cùng
một tick thú thấy vị trí bóng *đã mới*. Nếu đảo lại, thú luôn đuổi theo vị trí bóng của
frame trước → nhìn như bị "trễ một frame".

Chú ý `for` theo index thay vì `foreach`: vì `TickPet` có thể làm danh sách `Data.pets`
đổi (thú chết, trứng nở). `foreach` trên `List` bị đổi giữa vòng lặp sẽ ném
`InvalidOperationException`. Đây là một trong những lỗi C# hay gặp nhất.

Và `dirty flag`: `relationsDirty` / `recordsDirty` là kỹ thuật **hoãn công việc đắt** —
không chạy `EnsureRelations()` mỗi lần thêm thú, chỉ bật cờ và dọn một lần ở đầu tick.

### Giải thích: máy trạng thái trong `TickBehaviour`

Cấu trúc hàm (dòng 241–560) có 3 phần, đọc đúng thứ tự này mới hiểu:

```csharp
// PHẦN 1: hành động "không bị chen ngang" — đang làm thì làm cho xong
switch (rt.Action)
{
    case PetAction.Eat:
        if (!SourceUsable(rt.Food) || !NearFood(p, rt.Food)) { Think(p, rt); return; }
        float bite = Math.Min(dt, Math.Max(0f, rt.Timer)) / Balance.EatSeconds;
        p.hunger = Clamp01x100(p.hunger + Balance.MealHunger * bite);
        ...
        return;      // ← mọi case đều return: đã có việc thì không xét gì nữa
}

// PHẦN 2: việc bắt buộc, chen ngang được
if (p.needsPoop) { Begin(rt, PetAction.Poop, Balance.PoopSeconds); return; }

// PHẦN 3: đang trên đường đi đâu đó → cập nhật mục tiêu (bát có thể bị dời!)
if (rt.Action == PetAction.GoEat || rt.Action == PetAction.Beg) { rt.TargetX = FoodX(rt.Food); }
```

Mấy điểm kỹ thuật đáng học:

**`case PetAction.Tease when rt.Arrived:`** — `when` là *case guard* (C# 7). Cùng một
`Action` nhưng xử lý khác nhau tuỳ điều kiện, không cần `if` lồng trong `case`.

**Ăn theo tỉ lệ `bite`** thay vì cộng một cục khi xong:
```csharp
float bite = Math.Min(dt, Math.Max(0f, rt.Timer)) / Balance.EatSeconds;
```
Một bữa dài 300 giây. Nếu cộng `+15 hunger` lúc kết thúc thì bị nhấc giữa bữa = mất
trắng. Chia theo `dt` nghĩa là ăn được bao nhiêu tính bấy nhiêu. `Math.Min(dt, rt.Timer)`
chống việc `dt` lớn (tua thời gian) làm ăn quá phần.

**`Begin(rt, action, duration)`** — hàm tập trung mọi lần đổi trạng thái. Đây là mẫu quan
trọng: nếu mỗi chỗ tự gán `rt.Action = X; rt.Timer = Y;` thì chắc chắn sẽ có chỗ quên
reset một field. Một hàm vào duy nhất = một chỗ duy nhất phải đúng.

**`Think(p, rt)`** — hàm "quyết định làm gì tiếp". Mọi nhánh bế tắc đều gọi `Think`. Hãy
tìm và đọc riêng hàm này: nó là nơi tính xác suất có trọng số từ `PersonalityDef`
(`Wander`, `Idle`, `Sleep`, `Toy`, `Social`).

### Giải thích: `SimEvent` — Core báo tin mà không biết ai nghe

```csharp
public readonly struct SimEvent
{
    public readonly SimEventType Type;
    public readonly PetData Pet;      // null với sự kiện của căn nhà
}
public readonly List<SimEvent> Events = new List<SimEvent>();
```

Core **không được** gọi `SoundFx.Play()` hay `PetHud.ShowHeart()` — nó không thấy
UnityEngine. Thay vào đó nó ghi vào `Events`, và `GameController.DispatchEvents()` đọc:

```csharp
void DispatchEvents()
{
    foreach (var e in Sim.Events) Dispatch(e);
    Sim.Events.Clear();
}
```

Đây là **event queue** (không phải C# `event`). So sánh hai cách:

| | C# `event` / callback | Event queue (ở đây) |
|---|---|---|
| Core phải biết | kiểu delegate, ai subscribe | không gì cả |
| Thứ tự xử lý | ngay giữa lúc tick | sau khi tick xong, gọn |
| Test | phải gắn handler giả | `Assert` trực tiếp trên `sim.Events` |

Mở `Tests/EditMode/GameSimTests.cs` xem cách test kiểm `Events` — đó là lợi ích thực tế.

### Tự kiểm tra (chặng này quan trọng, trả lời bằng cách tìm code)
1. `Tick(dt)` với `dt = 3600` (tua 1 giờ) có cho kết quả giống gọi 3600 lần `Tick(1)`
   không? Tìm chỗ **không** giống và giải thích vì sao.
2. Hai con thú cùng muốn chỗ ngủ `BedSlot = 0` thì chuyện gì xảy ra? (`GameSim.Toys.cs`)
3. `Relation` được lưu ở **cả hai** con (`Model.cs` dòng 19 ghi "luôn bằng nhau"). Tìm
   hàm đảm bảo tính đối xứng đó trong `GameSim.Social.cs`.
4. `GameSim.Meta.cs` có `public Func<DateTime> Clock { get; set; } = () => DateTime.Now;`
   — vì sao không gọi thẳng `DateTime.Now`? (gợi ý: `MetaTests.cs`)

---

## Chặng 4 — Test: dùng test để đọc code (≈ 1.300 dòng, vừa)

| Thứ tự | File | Dòng |
|---|---|---|
| 15 | `Tests/EditMode/GameSimTests.cs` | 391 |
| 16 | `Tests/EditMode/BehaviourTests.cs` | 164 |
| 17 | `Tests/EditMode/SpeciesTests.cs` | 186 |
| 18 | `Tests/EditMode/ToyTests.cs` | 266 |
| 19 | `Tests/EditMode/SocialTests.cs` | 259 |
| 20 | `Tests/EditMode/MetaTests.cs` | 239 |

**Đọc test ngay sau Core, không để cuối.** Mỗi test là một đặc tả đã được chứng minh
đúng: "cho tình huống này, luật chơi phải ra thế này". Khi đọc `GameSim` thấy đoạn nào
không hiểu tại sao viết vậy, `Ctrl+F` tên hàm đó trong thư mục Tests — thường có một test
giải thích chính xác.

### Giải thích: `Game.Core.Tests.asmdef` và vì sao test chạy được không cần Unity scene

```json
{
  "name": "Game.Core.Tests",
  "references": ["Game.Core", "UnityEngine.TestRunner", "UnityEditor.TestRunner"],
  "includePlatforms": ["Editor"],
  "precompiledReferences": ["nunit.framework.dll"],
  "defineConstraints": ["UNITY_INCLUDE_TESTS"]
}
```

- `includePlatforms: ["Editor"]` → không bao giờ bị build vào game phát hành.
- `defineConstraints: ["UNITY_INCLUDE_TESTS"]` → assembly chỉ tồn tại khi bật test.
- `references: ["Game.Core"]` → test thấy Core, **không thấy View/Platform**. Nên không
  thể vô tình viết test phụ thuộc vào MonoBehaviour.

Đây là **EditMode test**: NUnit gọi `new GameSim(...)` rồi `sim.Tick(...)` trong vòng
lặp — không có frame, không có GameObject. 200 test chạy xong trong khoảng 1 giây.

### Giải thích: seed cố định = test lặp lại được

```csharp
var sim = new GameSim(data, seed: 12345);
```

`GameSim` dùng `readonly Random rng` khởi tạo từ `seed`. Cùng seed + cùng chuỗi `Tick` =
cùng kết quả, mọi lúc. Đây là lý do `rng` được **inject qua constructor** chứ không
`static Random`. `static Random` chia sẻ giữa các test → test A ảnh hưởng test B → lỗi
"chạy riêng thì pass, chạy cả bộ thì fail", loại bug khó nhất.

Nhận xét tương tự cho `Clock`: `Func<DateTime>` thay cho `DateTime.Now` để test nhiệm vụ
ngày có thể "giả vờ" hôm nay là 2026-01-01.

### Mẫu test hay dùng trong dự án: tick trong vòng lặp

```csharp
for (int i = 0; i < 600; i++) sim.Tick(1f);   // mô phỏng 10 phút
Assert.IsTrue(pet.stage == Stage.Baby);
```

Chú ý: tick nhiều lần với `dt` nhỏ, **không** tick một lần `dt = 600`. Vì máy trạng thái
cần nhiều bước để chuyển trạng thái (đi tới bát → ăn → tiêu → đi vệ sinh). Một tick lớn
sẽ nhảy qua các bước đó.

### Bài tập (làm thật, đây là bài tập giá trị nhất của lộ trình)
Viết một test mới trong `GameSimTests.cs`: thú không được chết nếu bát luôn đầy và không
có bãi phân nào, sau 48 giờ chơi. Gợi ý: `sim.RefillBowl()` trong vòng lặp.
Chạy bằng Unity → `Window > General > Test Runner > EditMode > Run All`.

---

## Chặng 5 — Keo dán: Bootstrap (≈ 470 dòng, vừa)

| Thứ tự | File | Dòng |
|---|---|---|
| 21 | `Bootstrap/GameBootstrap.cs` | 34 |
| 22 | `Bootstrap/GameController.cs` | 432 |

### Giải thích: game không có gì trong scene

```csharp
[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
static void Boot()
{
    if (Object.FindAnyObjectByType<GameController>() != null) return;   // chống chạy 2 lần
    var root = new GameObject("GameRoot");
    Object.DontDestroyOnLoad(root);
    root.AddComponent<InputBridge>();
    ...
}
```

`Main.unity` gần như rỗng. Mọi thứ dựng bằng code. Đánh đổi:

| Dựng bằng code (dự án này) | Dựng trong scene (cách Unity dạy) |
|---|---|
| Git diff đọc được, merge được | `.unity` là YAML khổng lồ, merge rất đau |
| Thứ tự khởi tạo rõ ràng, đọc một hàm là hiểu | phải click khắp Inspector mới biết |
| Không kéo-thả được, không xem trước được | artist/designer sửa được không cần code |
| Phải tự quản vòng đời | Unity lo hộ |

Với game pixel art do một người làm, toàn code là chọn đúng. Với game có team art, thì
không. Hãy biết cả hai và biết khi nào chọn cái nào.

`RuntimeInitializeLoadType.AfterSceneLoad` nghĩa là Unity tự gọi hàm này sau khi load
scene — **không cần** đặt một GameObject nào trong scene để kích hoạt. Rất tiện, nhưng
nhớ: static field không tự reset khi bấm Play lần hai trong Editor (nếu bật Domain
Reload = off). Đó là lý do bạn sẽ thấy rải rác trong dự án:

```csharp
[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
static void ResetStatics() => scale = 0;
```

Có trong `PixelGrid`, `FramePacer`, `HitRegistry`. Đây là bug kinh điển của Unity mà
dự án này đã xử lý — hãy để ý và học.

### Giải thích: `GameController` là "biên giới" duy nhất

Đọc file này với câu hỏi: *hàm nào chạm Core, hàm nào chạm View?*

```csharp
void Update()
{
    Sim.RoomWidth = PixelGrid.RoomWidthArt;   // View → Core (một giá trị duy nhất)
    Sim.Tick(Time.deltaTime * timeScale);     // chạy luật
    DispatchEvents();                          // Core → View
    SyncPetViews();                            // Core → View: tạo/huỷ GameObject
    ...
}
```

`SyncPetViews()` là mẫu rất hay dùng: **đối chiếu danh sách dữ liệu với danh sách
GameObject**, tạo cái thiếu, huỷ cái thừa. Core chỉ thêm/bớt `PetData` trong list; View
tự theo. Không chỗ nào trong Core gọi `Instantiate`.

Hãy đọc kỹ `Dispatch(SimEvent e)` (dòng 306) — đó là bảng tra "sự kiện nào → hiệu ứng
gì", và `PlaySound(SimEvent e)` (dòng 264).

### Giải thích: biên dịch có điều kiện cho công cụ debug

```csharp
#if UNITY_EDITOR || TM_DEBUG
    void OnDebugCommand(TrayCommand cmd) { ... }
#endif
```

`TM_DEBUG` được định nghĩa trong `Editor/ProjectSetup.cs`:
```csharp
static void BuildTest() => Build(TestBuildPath, new[] { "TM_DEBUG" }, autoRun: true);
static void BuildRelease() => Build(ReleaseBuildPath, new string[0], autoRun: false);
```
Bản phát hành **không chứa** code debug — không phải "ẩn đi", mà là không được biên dịch
vào. Người chơi không tua được thời gian để gian lận.

### Tự kiểm tra
1. `autosaveSeconds = 60f`. Nếu máy mất điện ở giây thứ 59 thì mất bao nhiêu tiến độ?
   `OnApplicationQuit` giúp được trong trường hợp nào, không giúp được trường hợp nào?
2. `CloseAllPanels()` — vì sao mỗi lúc chỉ cho mở một khung?
3. `TakeEgg` gọi `FindSpawnX` để "đặt ở chỗ thoáng nhất". Đây là luật chơi hay là
   trình bày? Nó nên nằm ở Core hay Bootstrap? (câu hỏi mở — tự lập luận)

---

## Chặng 6 — Lưu game (≈ 130 dòng, vừa, rất thực dụng)

| Thứ tự | File | Dòng |
|---|---|---|
| 23 | `Persistence/SaveService.cs` | 132 |

File ngắn nhưng dạy một thứ hầu hết tutorial game bỏ qua: **ghi file sao cho không mất
dữ liệu**.

### Giải thích: ghi nguyên tử (atomic write)

```csharp
// Ghi vào .tmp rồi thay thế
File.WriteAllText(tmpPath, json);
File.Replace(tmpPath, MainPath, null);   // hoặc Move
```

Nếu ghi trực tiếp vào `save.json` mà máy tắt giữa lúc ghi → file bị cắt đôi, JSON không
parse được, **mất toàn bộ tiến độ**. Ghi file tạm rồi `Replace` là thao tác mà filesystem
đảm bảo: hoặc file cũ còn nguyên, hoặc file mới đã hoàn chỉnh. Không có trạng thái giữa.

Dùng mẫu này cho **mọi** file quan trọng bạn từng ghi, trong mọi ngôn ngữ.

### Giải thích: sao lưu xoay vòng và một quyết định thiết kế tinh tế

```
bak2 → bak3,  bak1 → bak2,  save → bak1    (mỗi lần MỞ game, không phải mỗi lần lưu)
```

Xoay lúc mở game nghĩa là giữ được 3 *phiên chơi* trước, không phải 3 lần autosave gần
nhất (vốn gần như giống nhau).

Đọc kỹ comment ở dòng 28–32:

> Bản sao lưu CHỈ được dùng khi save.json còn đó nhưng hỏng; nếu save.json không tồn tại
> thì bắt đầu game mới, không "hồi sinh" thú cũ từ bản sao lưu.

Đây là quyết định đúng, và lý do không hiển nhiên: người chơi xoá `save.json` là **cố ý**
muốn chơi lại. Nếu backup tự hồi sinh thì tính năng "chơi lại" bị vỡ. Phân biệt "dữ liệu
hỏng" (cứu) với "dữ liệu bị xoá có chủ đích" (tôn trọng) là loại suy nghĩ phân biệt code
cẩn thận với code chỉ chạy được.

### Giải thích: nâng cấp phiên bản save

```csharp
public const int CurrentVersion = 2;
// SaveService: Migrate(data) khi data.version < CurrentVersion
```

Luật: field **thêm vào** thì không cần migrate (nhận default). Cần migrate khi **đổi nghĩa**
field cũ hoặc **đổi tên**. Hãy tìm xem `Migrate` hiện làm gì cho version 1 → 2.

### Bài tập
Mở save thật tại
`%USERPROFILE%\AppData\LocalLow\SonPhan\Taskbar Monster\save.json`, đọc bằng notepad,
đối chiếu từng key với `Model.cs`. Sửa tay `"hunger": 5` rồi mở game xem.

---

## Chặng 7 — Platform: nơi Windows gặp Unity (≈ 740 dòng, khó nhất về kỹ thuật)

| Thứ tự | File | Dòng |
|---|---|---|
| 24 | `Platform/PixelGrid.cs` | 39 |
| 25 | `Platform/TaskbarLocator.cs` | 38 |
| 26 | `Platform/Win32.cs` | 129 |
| 27 | `Platform/HitRegistry.cs` | 41 |
| 28 | `Platform/InputBridge.cs` | 116 |
| 29 | `Platform/WindowService.cs` | 302 |
| 30 | `Platform/TrayCommand.cs` | 24 |
| 31 | `Platform/TrayIcon.cs` | 306 |
| 32 | `Platform/FramePacer.cs` | 91 |

Chặng này **không phải kiến thức Unity**, mà là lập trình Windows qua C#. Nếu bạn chỉ
muốn học làm game, có thể đọc nhanh `Win32`/`TrayIcon` và quay lại sau. Nhưng nếu bạn
muốn hiểu "làm sao một app desktop hoạt động", đây là chương hay nhất.

### Giải thích: P/Invoke — gọi hàm C từ C#

```csharp
[DllImport("user32.dll", SetLastError = true)]
static extern int SetWindowLong(IntPtr hWnd, int nIndex, uint dwNewLong);
```

`extern` = thân hàm không ở C#, nằm trong DLL hệ thống. `DllImport` nói cho .NET runtime
biết tìm ở đâu. Những điểm hay sai:

- **`IntPtr`** là con trỏ/handle, kích thước theo nền tảng (4 byte trên 32-bit, 8 trên
  64-bit). Không bao giờ dùng `int` cho handle.
- **`StructLayout`** cho struct truyền qua biên: `RECT`, `POINT`, `APPBARDATA` phải có
  layout khớp byte-by-byte với C. Sai một field là crash hoặc dữ liệu rác.
- **`cbSize`**: `APPBARDATA` có field `cbSize` phải gán `Marshal.SizeOf(...)` — Windows
  dùng nó để biết bạn đang nói "phiên bản" struct nào.

### Giải thích: tổ hợp cờ cửa sổ — mẹo của cả dự án

Toàn bộ hiệu ứng "dải trong suốt nằm trên taskbar" đến từ mấy hằng số này:

```csharp
WS_EX_LAYERED    = 0x00080000;  // cửa sổ có alpha thật (bật DWM blend)
WS_EX_TRANSPARENT= 0x00000020;  // + LAYERED => chuột XUYÊN QUA
WS_EX_TOPMOST    = 0x00000008;  // luôn trên cùng
WS_EX_TOOLWINDOW = 0x00000080;  // không hiện trong taskbar và Alt-Tab
WS_EX_NOACTIVATE = 0x08000000;  // click vào không cướp focus app khác
```

Điểm thông minh nhất của dự án: `WS_EX_TRANSPARENT` được **bật/tắt động** mỗi frame.

```
HitRegistry.HitAny(con trỏ)?
   có  → tắt TRANSPARENT  → chuột tác dụng lên thú
   không → bật TRANSPARENT → click xuống desktop phía sau
```

Nhờ vậy cửa sổ "có lỗ" đúng chỗ. Đọc `HitRegistry` (41 dòng) rồi `WindowService` để thấy
toàn bộ cơ chế:

```csharp
static readonly List<Func<Vector2, bool>> targets = new();
public static void Register(Func<Vector2, bool> hitTest) => targets.Add(hitTest);
```

`Func<Vector2, bool>` là **delegate**: mỗi `PetView` tự đăng ký một hàm "điểm này có nằm
trên tôi không". `HitRegistry` không cần biết gì về thú hay UI — nó chỉ gọi danh sách hàm.
Đây là inversion of control ở dạng gọn nhất, đáng học kỹ.

`CaptureCount` giải một bug thật: đang kéo con thú mà con trỏ ra ngoài nó → `HitAny` trả
false → cửa sổ thành xuyên-qua → mất luôn thao tác kéo. Nên khi kéo thì tăng
`CaptureCount` để giữ cửa sổ "đặc".

### Giải thích: vì sao không dùng Input System của Unity

```csharp
/// Chuột toàn cục. Đọc được cả khi cửa sổ game không có focus hoặc đang click xuyên qua,
/// nên không dùng Input Manager / Input System của Unity.
public static Vector2 Position { get; private set; }
```

Input của Unity chỉ hoạt động khi cửa sổ **có focus**. Nhưng cửa sổ này có
`WS_EX_NOACTIVATE` — nó *không bao giờ* có focus. Nên `InputBridge` đọc trực tiếp:

```csharp
static bool ReadButton(out Vector2 pos)   // GetCursorPos + GetAsyncKeyState
static bool ReadRightButton() => Win32.IsKeyDown(Win32.VK_RBUTTON);
```

Và tự dựng lại các khái niệm mà Unity thường cho sẵn:

```csharp
public static bool Down { get; private set; }   // vừa bấm frame này
public static bool Held { get; private set; }   // đang giữ
public static bool Up   { get; private set; }   // vừa thả
```

`Down`/`Up` là **edge detection**: so trạng thái frame này với frame trước. Nếu bạn chưa
từng tự viết, hãy đọc kỹ `Update()` — đây là kỹ thuật dùng ở mọi nơi trong game.

Thêm một mẫu quan trọng:

```csharp
public static bool Consumed { get; private set; }
public static void Consume() => Consumed = true;
```

Một cú bấm chỉ được một đối tượng xử lý. `PetView` có
`[DefaultExecutionOrder(-10)]` nên chạy trước → ưu tiên hơn bát ăn nằm dưới nó. Đây là
cách giải quyết "click trúng nhiều thứ chồng nhau" mà không cần raycast layer phức tạp.

### Giải thích: `TrayIcon` và thread riêng — phần khó nhất

Đọc comment dòng 16–19 của file, rồi đọc đoạn này:

```csharp
public static readonly ConcurrentQueue<TrayCommand> Commands = new();
public static volatile bool PetsHidden;
static Thread thread;
```

Vấn đề: icon khay hệ thống báo sự kiện chuột bằng **window message**, cần một message
loop (`GetMessage`/`DispatchMessage`). Unity sở hữu message loop của cửa sổ chính và
không cho bạn chen vào. Giải pháp: tạo một **cửa sổ ẩn trên thread riêng** với message
loop riêng.

Nhưng API Unity **không an toàn đa luồng** — gọi `Instantiate` hay đọc `transform` từ
thread khác là crash. Nên thread tray tuyệt đối không gọi Unity; nó chỉ:

```
thread tray: nhận click → Commands.Enqueue(TrayCommand.ToggleHide)
main thread (WindowService.Update): Commands.TryDequeue(out cmd) → xử lý
```

Hai từ khoá cần hiểu:

- **`ConcurrentQueue<T>`**: queue an toàn đa luồng. Nếu dùng `Queue<T>` thường, hai
  thread cùng ghi/đọc sẽ làm hỏng cấu trúc nội bộ (lỗi ngẫu nhiên, cực khó tìm).
- **`volatile`**: báo compiler/CPU không được cache biến này vào register. Không có nó,
  main thread gán `PetsHidden = true` mà thread tray có thể đọc mãi giá trị cũ.

Mẫu "worker thread + queue + main thread xử lý" này dùng được cho mọi tình huống cần nói
chuyện với OS từ trong Unity (file watcher, socket, thiết bị ngoại vi). Rất đáng nắm.

### Giải thích: `FramePacer` — tiết kiệm pin

```
Active (đang kéo, chuột gần thú): VSync, ~60–75 FPS
Idle   (thú tự sinh hoạt):        ~30 FPS
Mini   (thu về tấm bảng):          20 Hz
Hidden (ẩn / có app fullscreen):    5 Hz
```

Đây là tư duy của **app thường trú**, khác hẳn game thường. Game này chạy cả ngày bên
taskbar; ngốn 100% GPU để vẽ 4 con slime là không chấp nhận được.

Cơ chế hay: bất kỳ script nào cần mượt chỉ gọi `FramePacer.RequestActive()` mỗi frame.
Không ai phải "tắt" — `activeUntil` là một **timestamp hết hạn**:

```csharp
static float activeUntil;
public static void RequestActive() => activeUntil = Time.unscaledTime + GraceSeconds;
```

Thêm `GraceSeconds` để không bật/tắt liên tục (hysteresis). Mẫu "xin, không ra lệnh" này
tránh được hoàn toàn lỗi "ai đó quên gọi Release()".

Và `VSyncCountFor(targetFps)`: thay vì `Application.targetFrameRate` (hẹn giờ bằng sleep,
nhịp không đều), dự án dùng `QualitySettings.vSyncCount` = "vẽ mỗi N lần quét màn hình".
Nhịp đều hơn → animation mượt hơn ở FPS thấp.

### Tự kiểm tra
1. Vì sao `WS_EX_TRANSPARENT` phải đi kèm `WS_EX_LAYERED` mới có tác dụng click-xuyên?
2. `TaskbarLocator` xử lý taskbar ở 4 cạnh (`ABE_LEFT/TOP/RIGHT/BOTTOM`). Thử đổi
   taskbar sang cạnh trên trong Windows và đoán code nào chạy.
3. `FramePacer.Hidden` được ai gán? Tìm chỗ phát hiện "có app fullscreen"
   (gợi ý: `QUNS_RUNNING_D3D_FULL_SCREEN` trong `Win32.cs`).

---

## Chặng 8 — Vẽ pixel art bằng code (≈ 1.250 dòng, vừa, nhiều "aha")

| Thứ tự | File | Dòng |
|---|---|---|
| 33 | `View/StripCamera.cs` | 53 |
| 34 | `View/PixelSprites.cs` | 604 |
| 35 | `View/CreatureSprites.cs` | 380 |
| 36 | `View/GroundShadow.cs` | 56 |
| 37 | `View/GroundView.cs` | 278 |

### Giải thích: camera 1 world unit = 1 screen pixel

```csharp
/// Camera orthographic với 1 đơn vị world = 1 pixel màn hình, gốc (0,0) ở góc dưới-trái.
/// Nhờ vậy toạ độ chuột (InputBridge) và toạ độ thú so sánh trực tiếp được.
```

Quyết định này làm biến mất cả một lớp bug. Không có `Camera.ScreenToWorldPoint` rải rác,
không có "sao sprite lệch 3 pixel". Chuột ở `(412, 18)` thì sprite ở world `(412, 18)`.

Nền xoá bằng `new Color(0, 0, 0, 0)` → alpha 0 → DWM thấy trong suốt. Cộng với
`WS_EX_LAYERED` ở chặng 7, đó là toàn bộ bí mật "cửa sổ trong suốt".

Có **3 hệ toạ độ** trong dự án, phải phân biệt rõ:

| Hệ | Đơn vị | Dùng ở | Đổi qua |
|---|---|---|---|
| pixel art | 1 px ảnh | Core (`PetData.x`), sprite nội bộ | `PixelGrid.ToScreen/ToArt` |
| pixel màn hình | 1 px thật | View, chuột, world Unity | — (= world) |
| UI point | 1 điểm giao diện | `UiCanvas` trong panel | `UiCanvas.ToUi`, `U` |

`PixelGrid.Scale` tính theo DPI (`4 * Screen.dpi / 96`), nên trên màn 150% thú to lên
tương ứng. Đây là chi tiết mà rất nhiều game pixel art làm sai.

### Giải thích: sprite là chuỗi ký tự

```csharp
static readonly Dictionary<char, Color32> Colors = new Dictionary<char, Color32> { ... };

public static Sprite Sack => Get("sack", new[]
{
    "..www..",
    ".wwwww.",
    "wwwwwww",
});
```

Mỗi ký tự = 1 pixel, tra màu trong `Colors`. Lợi ích rất thực:

- **Sprite nằm trong git diff.** Sửa một pixel thì diff hiện đúng một ký tự. File `.png`
  thì diff là "binary changed".
- **Không cần asset pipeline.** Không import, không meta, không atlas, không lo
  compression setting làm nhoè pixel.
- **Sinh được bằng thuật toán.** Xem `Bowl(int food, int capacity)`: hình bát được *tính*
  theo lượng đồ ăn, không phải 7 file ảnh riêng. Tương tự `Basket(int count)`,
  `Ball(int frame)`.

Chỗ đẹp nhất là chong chóng (`Pinwheel`, dòng 166–205):

> Mỗi cánh là một nêm 45°; khung hình lẻ xoay thêm 45° nên 8 khung là đủ một vòng.
> Sinh bằng code thay vì vẽ tay để các khung khớp nhau tuyệt đối.

Và `Ball(int frame)` giải thích một luật vàng của pixel art:

> 4 khung hình: sọc trượt ngang để trông như đang lăn (xoay sprite pixel theo góc lẻ sẽ
> bị nhoè, nên đổi khung thay vì xoay).

**Không bao giờ xoay sprite pixel art theo góc tuỳ ý** — bộ lọc sẽ phá vỡ lưới pixel.
Thay bằng sprite sheet nhiều khung.

### Giải thích: `Cache` — vì sao không tạo `Sprite` mỗi frame

```csharp
static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
```

`new Texture2D(...)` cấp bộ nhớ GPU — rất đắt, và không được GC dọn tự động như object C#
thường. Tạo mỗi frame = rò rỉ bộ nhớ. Cache theo key (ví dụ `"bowl_3_6"`) nên mỗi hình
chỉ dựng một lần.

Đây là **memoization** áp dụng vào tài nguyên. Nguyên tắc chung trong Unity: mọi thứ
"nặng" (Texture, Mesh, Material, AudioClip) phải được cache hoặc pool.

### Tự kiểm tra
1. `CreatureSprites` dựng hình thú theo loài × giai đoạn × khung hình. Nếu cache theo
   từng tổ hợp thì có bao nhiêu sprite tối đa? Có vấn đề bộ nhớ không?
2. `GroundShadow` là một component riêng. Vì sao không vẽ bóng trong `PetView`?

---

## Chặng 9 — Vẽ một con thú (≈ 750 dòng, vừa–khó, nhiều kỹ thuật animation)

| Thứ tự | File | Dòng |
|---|---|---|
| 38 | `View/PetView.cs` | 473 |
| 39 | `View/PetHud.cs` | 274 |

### Giải thích: View chỉ dịch thao tác thành lệnh

Đọc comment đầu `PetView.cs`:

> Mọi luật chơi nằm trong GameSim (Core); lớp này chỉ vẽ trạng thái và chuyển thao tác
> thành lệnh:
> - Bấm giữ rồi kéo: nhấc thú (`sim.PickUp`), thả ra thì rơi xuống (`sim.Drop`)
> - Rê chuột qua lại trên thú: xoa đầu (`sim.Pet`)

Chú ý `PetView` **không** tự sửa `PetData.happiness`. Nó gọi `sim.Pet(p)` và Core quyết
định cộng bao nhiêu (theo tính cách, theo loài, theo cooldown). Hãy tự kiểm chứng: tìm
trong `PetView.cs` xem có dòng nào gán vào field của `Data` không. Đó là thước đo kiến
trúc có được tôn trọng hay không.

Ngược lại, `PetView.Mode` (`Sim`/`Dragged`/`Falling`) là trạng thái **chỉ của View** —
Core không cần biết hiệu ứng rơi.

### Giải thích: animation thủ công bằng hàm sin

```csharp
void Animate(PetRuntime rt, float dt, float s)
{
    // sx, sy: tỉ lệ co giãn; offsetX/Y: lệch; angle: nghiêng
}
```

Không `Animator`, không `AnimationClip`. Tất cả bằng toán. Các kỹ thuật trong hàm này
dùng được ở mọi game:

- **Squash & stretch**: lúc nhảy thì `sy > 1, sx < 1`; lúc chạm đất ngược lại. Giữ
  `sx * sy ≈ 1` để nhìn như vật thể bảo toàn thể tích. Đây là nguyên tắc số 1 của
  animation, và chỉ cần 2 dòng code.
- **Dao động bằng `Mathf.Sin(t * speed)`**: thở, lắc, nhún. Rẻ và mượt.
- **Nhịp bước đi**: `Sin` theo khoảng cách đã đi, không theo thời gian → đi chậm thì bước
  chậm, tự động khớp.
- **Animation theo `rt.Timer` đếm ngược** (xem `AnimateEmote`):
  > Thời gian lấy theo `rt.Timer` (đếm ngược) để mỗi lần diễn giống nhau.

  Đây là điểm tinh tế: nếu dùng `Time.time` thì biểu cảm bắt đầu ở pha ngẫu nhiên, mỗi
  lần nhìn một kiểu. Lấy theo timer của hành động → animation **xác định**, lặp lại giống
  nhau. Nguyên tắc: animation nên bám vào *tiến độ của hành động*, không bám vào đồng hồ.

### Giải thích: `static Dictionary` làm registry

```csharp
static readonly Dictionary<string, PetView> Views = new ...;
public static PetView Find(PetData pet) => ...;
public static PetView PickAt(Vector2 p)      // con thú dưới điểm p, ưu tiên con vẽ trên
```

Tra `PetView` từ `PetData` mà không cần đi qua `GameController`. Đăng ký trong `Init`,
xoá trong `OnDestroy` — **cặp này phải luôn khớp nhau**, nếu quên `OnDestroy` thì
dictionary giữ reference tới GameObject đã huỷ → rò rỉ + bug "thú ma". Hãy kiểm tra cặp
register/unregister này, nó xuất hiện nhiều lần trong dự án (`HitRegistry` cũng vậy).

### Giải thích: sorting order và chiều sâu giả

`PetData.lane` (0 = trước, 1 = sau) chỉ ảnh hưởng cách vẽ:

```csharp
static readonly Color BackTint = new Color(0.86f, 0.86f, 0.9f, 1f); // lớp sau tối đi chút
```

Hai mẹo tạo chiều sâu 2D rẻ tiền mà hiệu quả: sorting order khác nhau + tint tối/lạnh hơn
cho lớp sau (mô phỏng aerial perspective). Thêm `UsingItem(rt)` → thú đang dùng đồ thì
được đẩy lên vẽ ngay trên món đồ đó.

### Giải thích: vì sao sprite chỉ dùng alpha 0 hoặc 1

Comment trong `PetHud.cs`:

> Mọi thứ vẽ bằng sprite đặc (alpha 0 hoặc 1) vì nền cửa sổ trong suốt không pha trộn
> đẹp các điểm ảnh bán trong suốt.

Ràng buộc thật của cửa sổ layered: pixel alpha = 0.5 sẽ trộn với nền desktop theo cách
khó đoán, thường ra viền xám bẩn. Nên toàn bộ art của game không có anti-aliasing và
không có bóng mờ. **Hạn chế kỹ thuật định hình phong cách nghệ thuật** — chuyện rất
thường gặp trong game dev.

---

## Chặng 10 — Giao diện: immediate mode GUI (≈ 930 dòng, vừa)

| Thứ tự | File | Dòng |
|---|---|---|
| 40 | `View/PixelFontRaster.cs` | 263 |
| 41 | `View/PixelText.cs` | 64 |
| 42 | `View/UiCanvas.cs` | 215 |
| 43 | `View/EggShopPanel.cs` | 43 |
| 44 | `View/SettingsPanel.cs` | 58 |
| 45 | `View/QuestPanel.cs` | 58 |
| 46 | `View/ToyTrayPanel.cs` | 57 |
| 47 | `View/CatalogPanel.cs` | 124 |
| 48 | `View/TrayPanel.cs` | 126 |
| 49 | `View/PetInfoPanel.cs` | 334 |
| 50 | `View/GuidePanel.cs` | 257 |

Đọc `UiCanvas` trước, rồi `EggShopPanel` (43 dòng — panel đơn giản nhất), rồi các panel
to dần. `PetInfoPanel` và `GuidePanel` là bài tập tổng hợp.

### Giải thích: immediate mode vs retained mode

```csharp
/// Vẽ giao diện kiểu "immediate mode": mỗi frame gọi Begin, các lệnh vẽ
/// (Rect, Text, Button…), rồi End.
```

Một panel trông như thế này:

```csharp
ui.Begin(origin, width, height);
ui.Frame(0, 0, w, h, UiCanvas.Panel, UiCanvas.PanelEdge);
ui.Text("Quầy trứng", 8, h - 14, UiCanvas.Ink);
if (ui.Button(8, 8, 60, 14, "Lấy trứng")) OnTake(speciesId);   // ← đây
ui.End();
```

Chú ý dòng `Button`: **không có callback, không có listener, không có `onClick.AddListener`**.
Hàm trả `true` đúng frame được bấm. So sánh hai mô hình:

| | Retained mode (Unity uGUI) | Immediate mode (ở đây) |
|---|---|---|
| Cây đối tượng | có, tồn tại lâu dài | không |
| Đồng bộ data → UI | phải tự làm (`text.text = ...`) | tự động, vì vẽ lại mỗi frame |
| Trạng thái UI | nằm trong các component | nằm trong code panel |
| Debug | Inspector xem được | đọc code |
| Chi phí | rẻ khi tĩnh | vẽ lại mỗi frame |

Immediate mode không bao giờ có bug "UI hiện số cũ" — vì nó không lưu số nào. Đây là lý
do Dear ImGui thống trị tooling game, và cũng là lựa chọn rất hợp cho dự án này.

"Vẽ lại mỗi frame" nghe đắt, nhưng:

```csharp
/// Bên dưới là một kho SpriteRenderer dùng lại, nên không tạo/huỷ đối tượng mỗi frame.
```

Đây là **object pooling**. `Begin()` reset con trỏ về đầu kho; mỗi lệnh vẽ lấy
SpriteRenderer tiếp theo (tạo mới nếu hết); `End()` ẩn những cái còn thừa. Số GameObject
hội tụ về đúng mức cần, không có allocation sau vài frame đầu. Hãy đọc kỹ cơ chế này —
pooling là kỹ thuật tối ưu quan trọng nhất trong Unity.

### Giải thích: `PixelFontRaster` — font tiếng Việt tự dựng

File này là ví dụ tốt nhất trong dự án về việc **giải một bài toán khó bằng cách phân
tích đúng cấu trúc**.

Bài toán: tiếng Việt có 134 chữ có dấu. Vẽ tay từng glyph = 134 × 12 dòng chuỗi, không
thể bảo trì.

Lời giải:

```
Chữ có dấu --Unicode FormD--> chữ gốc + dấu kết hợp --ghép lại--> glyph
"ế" → "e" + "◌̂" + "◌́"  → thân chữ e, mũ chồng trên, thanh sắc chồng trên mũ
```

```csharp
public const int MarkRows = 5;     // 5 hàng cho dấu (tối đa 2 dấu chồng: mũ + thanh)
public const int BodyRows = 7;     // 5 hàng thân + 2 hàng dưới chân (g, p, y, dấu nặng)
public const int LineHeight = MarkRows + BodyRows;
```

`string.Normalize(NormalizationForm.FormD)` tách "ế" thành 3 code point. Chỉ cần vẽ ~90
glyph cơ bản + 5 dấu, lắp ra toàn bộ. Riêng `đ`/`Đ` không tách được nên có hình riêng —
luôn có ngoại lệ, và xử lý ngoại lệ bằng một bảng tra nhỏ là hoàn toàn chấp nhận được.

Chú ý dòng 9: *"C# thuần (không phụ thuộc Unity) để test được"*. Cùng triết lý với Core.

### Tự kiểm tra
1. Hai panel cùng mở một lúc thì sao? Tìm `CloseAllPanels` trong `GameController` và giải
   thích vì sao immediate mode làm việc này dễ.
2. `UiCanvas.Toggle` trả về giá trị mới thay vì nhận `ref bool`. Hai cách khác nhau thế
   nào khi dùng?
3. `WindowService.RequestedHeight` — vì sao cửa sổ phải cao hơn dải? Khi không mở panel
   thì phần thừa đó thế nào?

---

## Chặng 11 — Hạ tầng còn lại (≈ 340 dòng, dễ)

| Thứ tự | File | Dòng |
|---|---|---|
| 51 | `View/SoundFx.cs` | 228 |
| 52 | `Editor/ProjectSetup.cs` | 114 |

### Giải thích: tổng hợp âm thanh 8-bit bằng code

```csharp
/// Âm thanh 8-bit tổng hợp bằng code lúc khởi động (sóng vuông, tam giác, nhiễu +
/// đường bao âm lượng, trượt cao độ) — không cần file âm thanh nào.
```

Dự án không có **một file .wav nào**. Mọi tiếng được sinh bằng cách ghi mẫu vào
`AudioClip`:

- **Sóng vuông**: `sample = (t * freq % 1 < 0.5) ? 1 : -1` → tiếng chip 8-bit.
- **Sóng tam giác**: mềm hơn, dùng cho tiếng ấm.
- **Nhiễu**: `rng` → tiếng nổ, tiếng phụt.
- **Đường bao (envelope)**: nhân biên độ theo thời gian để tiếng không "cạch" ở đầu/cuối.
  Không có envelope thì nghe như click.
- **Trượt cao độ (pitch slide)**: đổi `freq` theo thời gian → tiếng "pew" đi lên/xuống.

Nếu bạn muốn hiểu âm thanh số, đọc file này một lượt rồi tự thêm một tiếng mới. 30 phút
và bạn hiểu synthesis hơn đọc 10 bài blog.

Phần thiết kế cũng đáng học: **cooldown theo từng loại tiếng**.

```csharp
static float Cooldown(Sfx s) => s switch { ... };
static bool Jitter(Sfx s) => s == Sfx.Pop || s == Sfx.Eat || ...;
```

12 con thú cùng ăn mà không có cooldown = tiếng ồn. `Jitter` làm lệch nhẹ cao độ mỗi lần
phát để tiếng lặp không nghe máy móc. Hai mẹo nhỏ này tạo khác biệt lớn về cảm giác.

### Giải thích: script Editor

```csharp
[InitializeOnLoad]
static ProjectSetup() { ... }           // chạy khi Unity load assembly
[MenuItem("Taskbar Monster/...")]
static void ApplyMenu() { ... }
```

File này nằm trong `Assets/_Game/Editor/` — **tên thư mục quyết định**: Unity tự coi mọi
script trong thư mục tên `Editor` là editor-only, không bao giờ build vào game. Nó tự
cấu hình Player Settings (cửa sổ không viền, không focus) và dựng scene `Main`, nên clone
repo về là chạy được ngay, không cần làm 20 bước thủ công.

`BuildPipeline.BuildPlayer` với `extraScriptingDefines` chính là chỗ `TM_DEBUG` ở chặng 5
được bơm vào.

---

## Tổng kết: 12 ý tưởng đáng mang sang dự án sau

1. **Tách simulation khỏi rendering**, và dùng assembly definition để compiler *bắt buộc*
   điều đó (`noEngineReferences`). Ý tưởng mà không có cơ chế cưỡng chế thì sẽ bị vi phạm.
2. **Tách dữ liệu lưu (`PetData`) khỏi trạng thái tạm (`PetRuntime`).** Save nhỏ, bền,
   không có trạng thái nửa vời.
3. **Event queue thay vì callback** khi tầng dưới không nên biết tầng trên.
4. **Inject `Random` và `Clock`** qua constructor/property. Không `static DateTime.Now`,
   không `static Random`. Đây là điều kiện để test được.
5. **Tên hằng số chứa đơn vị** (`PerHour`, `Seconds`), đổi đơn vị một lần ở đầu hàm.
6. **Hành động tính theo tỉ lệ `dt`**, không cộng một cục khi kết thúc — để bị ngắt giữa
   việc vẫn đúng.
7. **Ghi file nguyên tử** (tmp + replace) cho mọi dữ liệu quan trọng.
8. **Delegate làm registry** (`List<Func<Vector2,bool>>`) để tầng dưới không cần biết
   tầng trên có những gì.
9. **Object pooling** cho mọi thứ tạo lại mỗi frame; cache cho mọi tài nguyên GPU.
10. **Data-driven**: khác biệt giữa các loại là *số* trong bảng, không phải `switch` trong
    logic.
11. **Animation bám tiến độ hành động**, không bám `Time.time` — để mỗi lần diễn giống nhau.
12. **Frame pacing** cho app thường trú. "Càng nhiều FPS càng tốt" chỉ đúng với game
    toàn màn hình.

---

## Cách học hiệu quả với lộ trình này

- **Mỗi chặng một buổi.** 11 chặng ≈ 11 buổi. Đừng cố đọc 1.000 dòng một lần.
- **Trả lời câu "Tự kiểm tra" bằng cách tìm code**, không đoán. Kỹ năng đọc codebase là
  kỹ năng *tìm*, không phải kỹ năng *nhớ*.
- **Sau mỗi chặng, sửa một thứ nhỏ rồi chạy.** Đổi `Balance.HungerPerHour` thành `60`,
  xem thú đói nhanh thế nào. Hiểu bằng tay nhanh hơn hiểu bằng mắt.
- **Chạy test sau mỗi lần sửa**: `Window > General > Test Runner > EditMode > Run All`.
  Bạn sẽ thấy ngay giá trị của 1.300 dòng test.
- **Khi bí ở một hàm trong Core**, tìm tên hàm đó trong `Tests/` — thường có một test
  giải thích đúng ý định.
- **Dùng git để đọc lịch sử.** 4 commit M0→M3 là 4 lớp tính năng xếp lên nhau:
  ```
  git show --stat 118a5c7   # M0: cửa sổ trong suốt
  git show --stat fbb40fb   # M1: một con thú + save
  git show --stat 5d1fa7e   # M2: nhiều thú, tính cách, quan hệ
  git show --stat b931ef3   # M3: loài, Alpha, nhiệm vụ, âm thanh
  ```
  Đọc `git show fbb40fb -- Assets/_Game/Core/GameSim.cs` để thấy `GameSim` lúc còn 200
  dòng — dễ hiểu hơn nhiều so với bản 969 dòng, rồi xem nó lớn lên thế nào.

### Thứ tự ưu tiên nếu bạn chỉ có ít thời gian

Muốn giỏi **C#**: chặng 1 → 3 → 4 → 7 (phần `TrayIcon`, threading).
Muốn giỏi **game Unity**: chặng 1 → 3 → 5 → 9 → 10.
Muốn giỏi **app desktop**: chặng 7 → 8 (StripCamera) → 11.
