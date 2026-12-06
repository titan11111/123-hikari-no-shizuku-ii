// 開始地点からボス部屋の手前まで、実際の移動処理で通れる入力列を自動で探し、最初から通しで再生して確かめる。
// 実行(Projectフォルダで): unity command script eval --file ../Tools/walkthrough.cs --project-path "$PWD"
var mapText = System.IO.File.ReadAllText("Assets/Data/stage01.txt");
var info = System.IO.File.ReadAllText("Assets/Data/stage01.json");
var clone = typeof(object).GetMethod("MemberwiseClone", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
// 入力ビット: 左1 右2 下8 ジャンプ16 ふわり32 ぶんれつ128
int[] actions = { 2, 18, 50, 1, 17, 49, 0, 16, 8, 10, 9 };
System.Func<int, int, SlimeVania.SlimeButtons> buttons = (m, prev) => new SlimeVania.SlimeButtons {
    Left = (m & 1) != 0, Right = (m & 2) != 0, Down = (m & 8) != 0, Jump = (m & 16) != 0, Float = (m & 32) != 0,
    JumpHit = (m & 16) != 0 && (prev & 16) == 0, SplitHit = (m & 128) != 0 && (prev & 128) == 0 };

var path = new System.Collections.Generic.List<int>();
System.Func<SlimeVania.StageWorld> replay = () => {
    var w = new SlimeVania.StageWorld(SlimeVania.SlimeGame.LoadMap(mapText, info), mapText, false);
    int prev = 0;
    foreach (var m in path) { w.Step(buttons(m, prev)); prev = m; }
    return w;
};

// 現在の状態から、goalを満たすまで幅優先で入力を探す(8tick単位)。
System.Func<System.Func<SlimeVania.SlimeMotor, bool>, string, bool> search = (goal, label) => {
    var world = replay();
    var start = (SlimeVania.SlimeMotor)clone.Invoke(world.Player, null);
    start.SplitPressed = null; start.TryEnterMachine = null;
    var queue = new System.Collections.Generic.Queue<(SlimeVania.SlimeMotor motor, int prev, System.Collections.Generic.List<int> inputs)>();
    var seen = new System.Collections.Generic.HashSet<string>();
    queue.Enqueue((start, path.Count > 0 ? path[path.Count - 1] : 0, new System.Collections.Generic.List<int>()));
    int expanded = 0;
    while (queue.Count > 0 && expanded < 3000000)
    {
        var node = queue.Dequeue();
        foreach (var action in actions)
        {
            var motor = (SlimeVania.SlimeMotor)clone.Invoke(node.motor, null);
            var inputs = new System.Collections.Generic.List<int>(node.inputs);
            int prev = node.prev;
            for (int t = 0; t < 8; t++)
            {
                var b = buttons(action, prev);
                motor.Step(b); motor.Animate(b);
                prev = action; inputs.Add(action);
                if (goal(motor)) { path.AddRange(inputs); return true; }
            }
            expanded++;
            var key = (int)(motor.X / 5) + "," + (int)(motor.Y / 5) + "," + motor.OnGround + motor.Seeping + (action & 16) + "," + (int)System.Math.Round(motor.Vx) + "," + (int)System.Math.Round(motor.Vy / 2);
            if (seen.Add(key)) queue.Enqueue((motor, prev, inputs));
        }
    }
    return false;
};

var report = new System.Text.StringBuilder();
var probe = replay();
var plates = probe.Plates.ConvertAll(p => (p.X, p.Y));
var lockSpot = probe.Locks[0];
int arenaColumn = -1;
foreach (var row in mapText.Split('\n')) if (row.IndexOf('A') >= 0) arenaColumn = row.IndexOf('A');

if (!search(m => m.OnGround && !m.Seeping && System.Math.Abs(m.X - (plates[0].Item1 - 30)) < 10 && System.Math.Abs(m.Y + m.H - (plates[0].Item2 + 3)) < 1, "plates"))
    return "STOP: 開始から踏み板の手前へ到達できない";
report.AppendLine("1 踏み板の手前まで到達: tick=" + path.Count);

// 分身を片方の板に残し、本体がもう片方へ歩く手順を探す。
bool opened = false;
var basePath = new System.Collections.Generic.List<int>(path);
foreach (var target in new[] { plates[1].Item1, plates[0].Item1 })
{
    var other = target == plates[0].Item1 ? plates[1].Item1 : plates[0].Item1;
    for (int offset = -70; offset <= 70 && !opened; offset += 2)
    foreach (var face in new[] { 2, 1 })
    {
        if (opened) break;
        path.Clear(); path.AddRange(basePath);
        if (!search(m => m.OnGround && !m.Seeping && System.Math.Abs(m.X - (target + 2 + offset)) < 2, "stand")) continue;
        for (int i = 0; i < 20; i++) path.Add(0);
        path.Add(face);
        for (int i = 0; i < 20; i++) path.Add(0);
        path.Add(128);
        for (int i = 0; i < 90; i++) path.Add(0);
        var w = replay();
        if (w.Chibi == null || !(w.Plates[0].On || w.Plates[1].On)) continue;
        int walk = other + 2 > w.Player.X ? 2 : 1, before = path.Count;
        for (int n = 0; n < 200; n++)
        {
            var b = buttons(walk, walk);
            w.Step(b); path.Add(walk);
            if (w.Gates[0].Opening) { opened = true; break; }
        }
        if (!opened) path.RemoveRange(before, path.Count - before);
    }
    if (opened) break;
}
if (!opened) return "STOP: 踏み板2枚で扉を開けられない\n" + report;
for (int i = 0; i < 60; i++) path.Add(0);
path.Add(128);
for (int i = 0; i < 60; i++) path.Add(0);
report.AppendLine("2 ぶんれつで扉1を開けた: tick=" + path.Count);

if (!search(m => m.OnGround && m.X > lockSpot.X - 40 && m.X < lockSpot.X - 14 && System.Math.Abs(m.Y + m.H - (lockSpot.Y + 14)) < 1, "lock"))
    return "STOP: 装置の手前へ到達できない\n" + report;
for (int i = 0; i < 20; i++) path.Add(8);
for (int i = 0; i < 50; i++) path.Add(10);
for (int i = 0; i < 100; i++) path.Add(0);
var after = replay();
report.AppendLine("3 装置: done=" + after.Locks[0].Done + " 扉2=" + after.Gates[1].Opening + " tick=" + path.Count);
if (!after.Locks[0].Done) return "STOP: 装置に入れない\n" + report;

if (!search(m => m.X > arenaColumn * 16, "arena")) return "STOP: ボス部屋へ到達できない\n" + report;
var end = replay();
report.AppendLine("4 ボス部屋に到達: x=" + end.Player.X.ToString("0") + " 目標x>" + arenaColumn * 16 + " tick=" + path.Count
    + " 秒=" + (path.Count / 60.0).ToString("0.0") + " checkpoint=" + end.Checkpoint + " silver=" + end.Silver);
System.IO.File.WriteAllText("../Tools/walkthrough_inputs.txt", string.Join(",", path));
return report.ToString();
