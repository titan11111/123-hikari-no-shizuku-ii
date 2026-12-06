// HTML版の記録(stage_oracle.txt)とC#のStageWorldを全コマ照合する。
// 実行(Projectフォルダで): unity command script eval --file ../Tools/compare_stage.cs --project-path "$PWD"
var C = System.Globalization.CultureInfo.InvariantCulture;
var mapText = System.IO.File.ReadAllText("Assets/Data/stage01.txt");
var info = System.IO.File.ReadAllText("Assets/Data/stage01.json");
SlimeVania.StageWorld world = null;
string name = "";
int cases = 0, frames = 0, matched = 0, failedCases = 0, previous = 0;
bool failed = false;
var report = new System.Text.StringBuilder();
var lines = System.IO.File.ReadAllLines("../Tools/stage_oracle.txt");
for (int i = 0; i < lines.Length; i++)
{
    var p = lines[i].Split(' ');
    if (p[0] == "CASE")
    {
        name = p[1];
        world = new SlimeVania.StageWorld(SlimeVania.SlimeGame.LoadMap(mapText, info), mapText, false);
        var start = world.Player;
        start.X = double.Parse(p[2], C); start.Y = double.Parse(p[3], C);
        start.SetCheckpoint(start.X, start.Y);
        cases++; previous = 0; failed = false;
        continue;
    }
    int m = int.Parse(p[0]);
    var input = new SlimeVania.SlimeButtons
    {
        Left = (m & 1) != 0, Right = (m & 2) != 0, Up = (m & 4) != 0, Down = (m & 8) != 0,
        Jump = (m & 16) != 0, Float = (m & 32) != 0,
        JumpHit = (m & 64) != 0 || ((m & 16) != 0 && (previous & 16) == 0),
        SplitHit = (m & 128) != 0 && (previous & 128) == 0
    };
    previous = m;
    world.Step(input);
    frames++;
    var pl = world.Player;
    var ch = world.Chibi;
    int plates = 0, locks = 0, gates = 0, items = 0, chests = 0;
    for (int k = 0; k < world.Plates.Count; k++) if (world.Plates[k].On) plates |= 1 << k;
    for (int k = 0; k < world.Locks.Count; k++) if (world.Locks[k].Done) locks |= 1 << k;
    for (int k = 0; k < world.Gates.Count; k++) if (world.Gates[k].Opening) gates |= 1 << k;
    foreach (var item in world.Items) if (item.Dead) items++;
    foreach (var chest in world.Chests) if (chest.Used) chests++;
    var got = new double[] { pl.X, pl.Y, pl.Vx, pl.Vy, pl.OnGround ? 1 : 0, pl.H, pl.InMachine ? 2 : pl.Seeping ? 1 : 0,
        ch != null ? 1 : 0, ch != null ? ch.X : 0, ch != null ? ch.Y : 0, plates, locks, gates, world.Checkpoint,
        items, chests, world.Lifts.Count > 0 ? world.Lifts[0].X : 0, pl.SquashX };
    int bad = -1;
    for (int k = 0; k < got.Length; k++)
        if (System.Math.Abs(got[k] - double.Parse(p[k + 1], C)) > 1e-7) { bad = k; break; }
    if (bad < 0) { matched++; continue; }
    if (!failed)
    {
        failed = true; failedCases++;
        if (failedCases <= 8)
            report.AppendLine(name + " line " + i + " field " + bad + " html=" + p[bad + 1] + " unity=" + got[bad].ToString(C));
    }
}
return "cases=" + cases + " failedCases=" + failedCases + " frames=" + frames + " matched=" + matched + "\n" + report;
