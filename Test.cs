using System;
using System.Linq;
class Test
{
    [STAThread]
    static void Main()
    {
        try
        {
            Desktop.SetThreadDpiAwarenessContext(new IntPtr(-4));
            using (var d = Desktop.Get(Preferences.Fresh()))
            {
                Console.WriteLine(d.Signature + " " + d.Reason + " count " + d.Items.Count + " icons " + d.Items.Count(e => e.Icon != null));
                Console.WriteLine("original " + d.Valid(d.Match(d.Capture())) + " plan " + d.Valid(Planner.Plan(d, true)));
            }
            var rand = new Random(5);
            for (int j = 0; j < 500; j++)
            {
                var d = new Desktop { Cols = rand.Next(2, 31), Rows = rand.Next(2, 16), X = 20, Y = 2, DX = 115, DY = 147 };
                d.W = d.Cols * d.DX; d.H = d.Rows * d.DY;
                int count = rand.Next(1, d.Cols * d.Rows + 10);
                for (int k = 0; k < count; k++) d.Items.Add(new Entry { Name = k.ToString(), Group = rand.Next(0, 11) });
                foreach (bool s in new[] { true, false }) { var t = Planner.Plan(d, s); if (count > d.Cols * d.Rows ? t != null : !d.Valid(t)) throw new Exception("bad " + j); }
            }
            Console.WriteLine("1000 passed");
        }
        catch (Exception ex) { Console.WriteLine(ex); Environment.ExitCode = 1; }
    }
}
