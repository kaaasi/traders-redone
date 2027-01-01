namespace Traders.Core.State;

/// <summary>
/// Offsets of the game state in the original data segment (DGROUP = load segment + 0x28DC)
/// of T.EXE (SHA-256 b73a2170...af0185). Derivation and evidence per field:
/// docs/analyse/DATENLAYOUT.md. Names marked "(tentative)" there are not yet confirmed.
/// Per-player arrays are indexed by the player number 0..3 with the stride given in the
/// comment; the field grid is indexed by x*6+y (x = column 0..8, y = row 0..5).
/// </summary>
public static class DgroupLayout
{
    /// <summary>Paragraph of DGROUP relative to the load image.</summary>
    public const int Segment = 0x28DC;

    /// <summary>Bytes from DS:0000 up to the stack segment (SS = 0x2E66), initialised data + BSS.</summary>
    public const int Size = 0x58A0;

    public const int PlayerCount = 4;
    public const int WareCount = 4;
    public const int FieldColumnsMax = 9;
    public const int FieldRowsMax = 6;
    public const int StationCount = 12;
    public const int WealthHistoryLength = 40;
    public const int RobotPartCount = 6;

    // ---- settings (initialised data, defaults in T.EXE) -------------------------------
    public const int ControlDevice = 0x083C;   // byte[4]  signed  3 left keys, 4 right keys (Input.KeyControls); the original also 0, 1, 2, 5
    public const int IsComputer = 0x0840;      // byte[4]  0 = human, 1 = computer
    public const int Level = 0x08EA;           // word     0..3, -1 = user defined
    public const int RobotCycle = 0x08EC;      // byte     1..4
    public const int LandType = 0x08F1;        // byte     0 RANDOM, 1 REAL (not saved)
    public const int InitialCash = 0x08F2;     // word     500..2000 step 500
    public const int Target = 0x08F4;          // dword    10000..50000 step 10000
    public const int TimeLimit = 0x08F8;       // byte     10..30 step 10
    public const int LottoReturns = 0x08F9;    // byte     0 LOW, 1 NORM, 2 HIGH
    public const int FieldColumns = 0x08FC;    // word     4..9
    public const int FieldRows = 0x08FE;       // word     3..6
    public const int PiratePresence = 0x0900;  // word     0 NONE .. 3 HIGH
    public const int Sound = 0x10A7;           // word     0 off, 1 on (not saved)
    public const int RandomSeed = 0x10D2;      // dword    random() state (not saved!)

    // ---- settings in BSS -----------------------------------------------------------
    public const int ComputerIq = 0x2E8E;      // word     0 DIM, 1 GOOD, 2 SHREWD, 3 MEAN
    public const int Catastrophes = 0x2F30;    // byte     bool
    public const int RobotBattle = 0x411A;     // byte     bool
    public const int OilConsumption = 0x45BA;  // byte     bool
    public const int GemTrading = 0x4BF2;      // byte     bool

    // ---- global game state ------------------------------------------------------------
    public const int FieldOwner = 0x4442;      // sbyte[9*6]  -1 = nobody
    public const int FieldKind = 0x2EB1;       // sbyte[9*6]  -2 = empty, 0..2 production, 3 rocket, 4 HQ
    public const int FieldQuality = 0x45DA;    // sbyte[9*6]  land quality (index into table DS:0902)
    public const int FieldTotal = 0x2F05;      // sbyte       columns*rows
    public const int StationVisited = 0x2F1A;  // byte[12]
    public const int StationKind = 0x44F4;     // word[12]    0..2 (6/4/2 stations per kind)
    public const int StationValue = 0x348A;    // word[12]    -1, 10 or 0..3
    public const int WarePrice = 0x4898;       // word[4]     price per ware unit (init 3)
    public const int Weather = 0x40E6;         // sbyte       0..5 (SUNNY..BLIZZARD)
    public const int Week = 0x4B9A;            // word        round counter (wealth history index)
    public const int Unknown4580 = 0x4580;     // sbyte       init -1 (tentative: player marked by event 11A3)
    public const int BaseUnit = 0x3CF0;        // dword       initial cash / 40
    public const int GemPriceFactor = 0x4436;  // dword       40..160 (random(120)+40 at start)
    public const int ActivePlayer = 0x37AA;    // sbyte       current player / player loop variable (not saved)
    public const int KeyState = 0x3D47;        // byte[128]   key state per scancode, set by the keyboard handler 27C6 (not saved)

    // ---- per player --------------------------------------------------------------------
    public const int HqX = 0x40FE;             // sbyte[4]    -1 = no HQ yet
    public const int HqY = 0x4102;             // sbyte[4]
    public const int Rockets = 0x4BAC;         // word[4]     init 5, max 10 in the shop
    public const int Oil = 0x4520;             // word[4]     init 40 (= full)
    public const int GemCredit = 0x300E;       // word[4]     init 50, gem trade account (unit BaseUnit/100), max 2000
    public const int Gems = 0x37AF;            // sbyte[4]    init 2, max 10
    public const int Cash = 0x3CD2;            // dword[4]    init InitialCash
    public const int Station = 0x450E;         // word[4]     chosen station, -1 = none
    public const int FatMikeFlag = 0x4BC2;     // byte[4]     set/cleared by Fat Mike's rent (tentative)
    public const int Unknown40F6 = 0x40F6;     // word[4]     init 0,2,1,0 (module 11A3, tentative)
    public const int Unknown4BBE = 0x4BBE;     // byte[4]     module 135D (tentative)
    public const int FieldCount = 0x4BA8;      // byte[4]     fields owned
    public const int FieldsByKind = 0x2EE7;    // sbyte[4][4] stride 4: fields per kind 0..3
    public const int Stock = 0x3CF4;           // word[4][4]  stride 8: stock per ware, init 70, max 999
    public const int WealthHistory = 0x411C;   // dword[4][40] stride 0xA0: total wealth per week
    public const int RobotParts = 0x43CE;      // byte[4][6]  stride 6 (robot battle, tentative)
    public const int Robot376C = 0x376C;       // uword[4]    stride 4 (robot battle, tentative)
    public const int Robot376E = 0x376E;       // uword[4]    stride 4 (robot battle, tentative)
    public const int Robot2EF8 = 0x2EF8;       // uword[4]    (robot battle, tentative)
    public const int Robot377C = 0x377C;       // byte[4]     init 1 (robot battle, tentative)
    public const int Robot40EC = 0x40EC;       // uword[4]    init 50 (robot battle, tentative)
    public const int Robot33DC = 0x33DC;       // uword[4]    init 30 (robot battle, tentative)
    public const int Robot3016 = 0x3016;       // uword[4]    init 0 (robot battle, tentative)

    // ---- derived weekly values and loop variables (round 3, track "regeln"; docs/analyse/DATENLAYOUT.md §7) ----
    public const int LoopWare = 0x45D0;        // word        global loop variable (ware / kind), left behind by loops
    public const int ShopOil = 0x4B98;         // word        oil stock of the shop, set by 1777:02DC
    public const int OilPrice = 0x43F4;        // word        set by 1777:02DC, at least 1
    public const int RocketPrice = 0x48A0;     // word        set by 1777:02DC
    public const int LottoPrize = 0x34A2;      // word        set by 1777:02DC, at least 20 (tentative: prize/pool)
    public const int LottoPrice = 0x40CC;      // word        LottoPrize / 32 (tentative: ticket price)
    public const int LandPrice = 0x3746;       // word        set by 1777:02DC, 100..550
    public const int LimitLow = 0x2F26;        // sbyte       min(30, F/2 + 3) from 0609:1178 (meaning open)
    public const int LimitHigh = 0x48A2;       // sbyte       min(30, F/2 + 6) from 0609:1178 (meaning open)
    public const int CurrentWealth = 0x2F06;   // dword[4]    total wealth per player, set by 0825:06CB
    public const int Rank = 0x3D42;            // byte[4]     3 - number of others with wealth <= own (ties count)
    public const int RankUnique = 0x302A;      // byte[4]     rank with ties broken toward the lower player number
    public const int ProductionShares = 0x342C; // byte[4][3] stride 3: percent of the production fields per kind
    public const int ProductionResult = 0x48F4; // byte[9][26] stride 26: production per field (4..60), see 22A3:0003
    public const int ProductionIdle = 0x57F0;  // word        owned fields that produced nothing this week (tentative)
    public const int ProductionActive = 0x57F2; // word       fields that consumed stock and produced (tentative)
    public const int LoopX = 0x2EB0;           // sbyte       global loop variable field column
    public const int LoopY = 0x2F00;           // sbyte       global loop variable field row
    public const int KindWare = 0x08E4;        // sbyte[3]    ware consumed by field kind 0..2 (initialised data)
    public const int QualityTable = 0x0902;    // sbyte[3][4] stride 4: yield bonus per kind and land quality
    public const int AuctionBestBid = 0x2BBE;  // word        highest bid of the ware auction, 0 = none (tentative, 0C29:04B6)
    public const int AuctionStartPrice = 0x2BC2; // word      ware price at the start of the auction (0B9F:0093)
    public const int WeatherTable = 0x112C;    // sbyte[3][6] stride 6: percent change per kind and weather

    // ---- robot purchase (round 10, track "kauf"; docs/routines/1C68_000B_roboterphase.md, DATENLAYOUT.md "R10 kauf") ----
    // Robot fields 18..25 keep their saved names above; purchase item k = 1..7 is stored in field 18 + k (see RobotStock).
    public const int RobotFights = 0x45D2;     // byte[4]     1 = robot takes part in the battle (0EDE:0322)
    public const int RobotBudget = 0x4BF4;     // dword[4]    money left for the robot purchase (1C68:01A8, 0812)
    public const int RobotPrice = 0x3CBC;      // dword[4]    price of the selected item (1C68:0A28 via 0515/0681/0812)
    public const int RobotShop = 0x3CB7;       // byte[4]     counter the pointer stands at (0..4, table DS:0E85), FF none
    public const int RobotItem = 0x44C2;       // sbyte[4]    selected item (0..7 stock, 8..11 type, 12.. parts), FF none
    public const int RobotType = 0x2F01;       // sbyte[4]    chosen robot type (item - 8), FF none
    public const int RobotStep = 0x443E;       // sbyte[4]    horizontal step of the pointer per frame (-2, 0, +2)
    public const int RobotStock = 0x48A4;      // word[4][8]  stride 16: purchase items 0..7 while shopping (1C68:02ED)
    public const int RobotStockStride = 16;
    public const int RobotItemLimit = 0x08A2;  // word[8]     upper limit per stock item (initialised data)
    public const int RobotPlayersDone = 0x547A; // word       players that left the shop; the purchase ends at 4
    public const int RobotDrawPlayer = 0x0E72; // word        player whose panel is redrawn this frame, cycles 0..3
    public const int RobotWalkSound = 0x0F0A;  // byte        1 while the walking sound plays (1C68:1824)
    public const int RobotAnimation = 0x5470;  // byte[9]     frame counters of the shop animations (1C68:14D7..16F4)
    public const int MoveDelay = 0x3786;       // dword[4]    input delay of 0E9E (also ControlReader.MoveDelay)
    public const int FireDelay = 0x302E;       // dword[4]    fire delay of 0E9E (also ControlReader.FireDelay)
    public const int ObjectRecords = 0x330C;   // byte[8][26] object records (GRAFIK.md §4): +2 height, +14h x, +16h y
    public const int ObjectStride = 26;
    public const int ObjectHeight = 0x330E;    // word        ObjectRecords + 2
    public const int ObjectX = 0x3320;         // word        ObjectRecords + 14h
    public const int ObjectY = 0x3322;         // word        ObjectRecords + 16h
    public const int RobotPhaseMode = 0x43B2;  // byte[4]     in the purchase: 0Bh walking, 0Ch at a counter; lineup 0Eh placing
                                               //             battle (R11): 0Fh waiting/boarding, 10h on the field

    // ---- robot battle state (round 11, lane "zug" advance PR; docs/routines/0EDE_1D67_kampfhilfen.md, DATENLAYOUT.md "R11 zug") ----
    // Fields written by more than one battle lane (call hull of 0EDE:0009 and 0535:06CE, checked against the disassembly incl.
    // indexed targets); meanings marked "tentative" are read from the code, not yet confirmed by a lane that ports the writer.
    // Already named and reused: ActivePlayer 37AA, RobotPhaseMode 43B2, FireDelay 302E, MoveDelay 3786, Cash 3CD2, Stock 3CF4,
    // LoopWare 45D0, Robot376C/376E (ammunition), RobotParts 43CE, ObjectRecords 330C.
    public const int BattleFlags = 0x37C7;     // byte        loop runs while ≠ 0 (with BattleAlive, RocketsInFlight); bit 0 field
                                               //             redraw (1E7E:0BCA, cleared by 150F:012E), bit 1 (0EDE:136C, cleared by 1D7E)
    public const int BattleAlive = 0x3488;     // byte        bit PlayerBits 08C6[p] per robot still in the battle; 0009 sets 0Fh
    public const int BattleCountdown = 0x3D1A; // word        0009: 1, minus 1 per loop pass, 0 → 2710h (tentative)
    public const int BattleMoved = 0x40F4;     // byte        0009 clears it per pass; the moves 0623/06B0/073E set 1; 23BA reads it
    public const int BattleEscKey = 0x3D48;    // byte        KeyState + 1 (scancode 1, Esc): 0009 ends without a frame when ≠ 0
    public const int RocketsInFlight = 0x2C3E; // byte        0A37 adds 1, 0DC7 subtracts 1 (tentative)
    public const int ShotState = 0x2EA8;       // word[4]     0 none, 1 flying (0A37), 2 exploding (0C0D/0DC7/0FA1)
    public const int LaserCooldown = 0x3CE8;   // word[4]     0A37 sets 50h for weapon 0; 1D26 counts down (tentative)
    public const int RocketTarget = 0x2C22;    // sbyte[4]    target player of weapon 1 (0EDE:1AAC), FFh none
    public const int ShotDirX = 0x2C2E;        // word[4]     step of the shot, from table 070F by direction (tentative)
    public const int ShotDirY = 0x2C36;        // word[4]     step of the shot, from table 071F by direction (tentative)
    public const int RocketFlying = 0x2C3F;    // byte[4]     1 while the player's rocket flies (0A37 sets, 1039 clears)
    public const int ShotRange = 0x2F28;       // word[4]     steps left (0A37: table 06BA × (part/10 + 1); 0C0D counts down)
    public const int ShotSteps = 0x3424;       // word[4]     steps done (0A37: 0; 0C0D adds 1)
    public const int ShotDirection = 0x3478;   // word[4]     direction of the shot at the start (RobotDirection)
    public const int ShotWeapon = 0x3748;      // byte[4]     weapon of the shot (0 or 1)
    public const int ShotX10 = 0x44E2;         // word[4]     shot x in tenths of a pixel
    public const int ShotY10 = 0x44EA;         // word[4]     shot y in tenths of a pixel
    public const int RobotCellX = 0x4BE2;      // word[4]     field cell of the robot (0489: StartX)
    public const int RobotCellY = 0x4BEA;      // word[4]     field cell of the robot (0489: StartY)
    public const int RobotX10 = 0x375C;        // word[4]     robot x in tenths of a pixel ((8·cell + 35h)·10 in 0489)
    public const int RobotY10 = 0x3764;        // word[4]     robot y in tenths of a pixel ((8·cell − 4)·10 in 0489)
    public const int RobotIndex = 0x3D14;      // byte[4]     quadrant of the robot's cell (09C3): 0489 writes p (start quadrant), 073E the new cell's (#351)
    public const int RobotDirection = 0x43E6;  // word[4]     facing 0..0Fh; also the object frame (22CF) (tentative)
    public const int RobotTurn = 0x2C1E;       // byte[4]     pose shown as frame 12h + value when ≠ 0 (1D67) (tentative)
    public const int HitFlash = 0x3782;        // byte[4]     frame 13h − value while ≠ 0 (set 4 by 091F, 11DA, 1B83) (tentative)
    public const int Robot37A6 = 0x37A6;       // byte[4]     counter of the move and hit routines (1851: 0) (tentative)
    public const int Robot2C26 = 0x2C26;       // word[4]     016D tests it, 141A sets 3E8h (tentative)
    public const int Robot3C98 = 0x3C98;       // dword[4]    frames counted by 1CD1, compared by 0548 and the AI (tentative)
    public const int Robot3D22 = 0x3D22;       // word[4][4]  stride 8, per ware; 0388 clears, 141A adds (tentative)
    public const int Robot4BDA = 0x4BDA;       // word[4]     money loot, low word of Dgroup.RobotLoot (#541); 0388 clears, 141A adds, 1C2D pays
    public const int Robot4BBA = 0x4BBA;       // sbyte[4]    state of the AI target (FFh none; 073E, 150F, hits) (tentative)
    public const int Robot43C6 = 0x43C6;       // sbyte[4]    073E and 150F write (FFh none) (tentative)
    public const int Robot45C0 = 0x45C0;       // byte[4]     073E clears, 150F sets 0/1 (tentative)
    public const int FieldAnimX = 0x54AA;      // word        field animation 1E7E:09FD/0BCA: x
    public const int FieldAnimY = 0x54AC;      // word        field animation: y
    public const int FieldAnimStepX = 0x54AE;  // sbyte       field animation: step x per frame, FFh = backwards
    public const int FieldAnimStepY = 0x54AF;  // sbyte       field animation: step y per frame
    public const int FieldAnimFrames = 0x0F88; // word        frames of the field animation left (09FD sets, 0BCA counts down)
    public const int FieldAnimDelay = 0x0F92;  // word        delay of the field animation (0BCA, reset to 0Ah)
    public const int ObjectFrame = 0x3324;     // word        ObjectRecords + 18h (frame of the object; objects 4..7 = robots)

    /// <summary>Index into the field grid arrays (x = column, y = row).</summary>
    public static int FieldIndex(int x, int y) => x * FieldRowsMax + y;
}
