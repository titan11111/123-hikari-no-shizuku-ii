// HTML版の記録(motion_oracle.txt)とC#のSlimeMotorを全コマ照合する。
// 実行(Projectフォルダで): unity command script eval --file ../Tools/compare_motion.cs --project-path "$PWD"
var C = System.Globalization.CultureInfo.InvariantCulture;
var lines = System.IO.File.ReadAllLines("../Tools/motion_oracle.txt");
var map = SlimeVania.SlimeGame.LoadMap(
    System.IO.File.ReadAllText("Assets/Data/stage01.txt"), System.IO.File.ReadAllText("Assets/Data/stage01.json"));

var head = lines[0].Split(' ');
int mapDiff = 0;
for (int y = 0; y < map.Rows; y++)
    for (int x = 0; x < map.Columns; x++)
        if ((int)map.At(x, y) != System.Convert.ToInt32(head[3][y * map.Columns + x].ToString(), 16)) mapDiff++;

SlimeVania.SlimeMotor motor = null;
string name = "";
int cases = 0, frames = 0, matched = 0, failedCases = 0, previous = 0;
bool failed = false;
var report = new System.Text.StringBuilder();
for (int i = 1; i < lines.Length; i++)
{
    var p = lines[i].Split(' ');
    if (p[0] == "CASE")
    {
        name = p[1];
        motor = new SlimeVania.SlimeMotor(map, double.Parse(p[2], C), double.Parse(p[3], C));
        cases++; previous = 0; failed = false;
        continue;
    }
    int m = int.Parse(p[0]);
    var input = new SlimeVania.SlimeButtons
    {
        Left = (m & 1) != 0, Right = (m & 2) != 0, Up = (m & 4) != 0, Down = (m & 8) != 0,
        Jump = (m & 16) != 0, Float = (m & 32) != 0,
        JumpHit = (m & 64) != 0 || ((m & 16) != 0 && (previous & 16) == 0)
    };
    previous = m;
    motor.Step(input); motor.Animate(input);
    frames++;
    var got = new double[] { motor.X, motor.Y, motor.Vx, motor.Vy, motor.OnGround ? 1 : 0, motor.H,
        motor.Seeping ? 1 : 0, motor.FloatGauge, motor.SquashX, motor.SquashY };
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
return "mapDiff=" + mapDiff + " cases=" + cases + " failedCases=" + failedCases + " frames=" + frames
    + " matched=" + matched + "\n" + report;
