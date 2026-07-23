using SmartMacroAI.Core;
using SmartMacroAI.Models;
using System.Drawing;
using System.Drawing.Imaging;

var logs = new List<string>();
var script = new MacroScript
{
    Name = "Engine smoke",
    Actions =
    [
        new SetVariableAction { VarName = "n", Value = "0" },
        new RepeatAction
        {
            RepeatCount = 3,
            IntervalMs = 0,
            LoopActions = [new SetVariableAction { VarName = "n", Value = "1", Operation = "Increment" }]
        },
        new IfVariableAction
        {
            VarName = "n",
            CompareOp = "==",
            Value = "3",
            ThenActions = [new LogAction { Message = "branch-ok" }],
            ElseActions = [new LogAction { Message = "branch-failed" }]
        }
    ]
};

var engine = new MacroEngine();
engine.Log += logs.Add;
await engine.ExecuteScriptAsync(script, CancellationToken.None);

if (!logs.Any(line => line.Contains("branch-ok", StringComparison.Ordinal))
    || logs.Any(line => line.Contains("branch-failed", StringComparison.Ordinal)))
    throw new InvalidOperationException("Variable-only Repeat/IfVariable flow failed.");

using var cts = new CancellationTokenSource(100);
var infinite = new MacroScript
{
    Name = "Cancellation smoke",
    RepeatCount = 0,
    Actions = [new WaitAction { Milliseconds = 500, DelayMin = 500, DelayMax = 500 }]
};
bool cancelled = false;
try { await new MacroEngine().ExecuteScriptAsync(infinite, cts.Token); }
catch (OperationCanceledException) { cancelled = true; }

if (!cancelled)
    throw new InvalidOperationException("Cancellation did not stop an infinite macro.");

Console.WriteLine("ENGINE_SMOKE_OK repeat=3 branch=then cancellation=ok");

string templatePath = Path.Combine(AppContext.BaseDirectory, "vision-template.png");
using (var template = new Bitmap(40, 30))
using (Graphics g = Graphics.FromImage(template))
{
    g.Clear(Color.White);
    g.FillRectangle(Brushes.Black, 4, 4, 32, 22);
    g.DrawLine(Pens.White, 4, 4, 35, 25);
    template.Save(templatePath, ImageFormat.Png);
}
using (var source = new Bitmap(180, 120))
using (Graphics g = Graphics.FromImage(source))
{
    g.Clear(Color.Gray);
    using var template = new Bitmap(templatePath);
    g.DrawImageUnscaled(template, 70, 45);
    Point? match = VisionEngine.FindImageInBitmap(source, templatePath, 0.95);
    if (match is null || Math.Abs(match.Value.X - 90) > 2 || Math.Abs(match.Value.Y - 60) > 2)
        throw new InvalidOperationException($"Vision template match failed: {match}.");
}

byte[] ocrPng;
using (var bitmap = new Bitmap(520, 110))
using (Graphics g = Graphics.FromImage(bitmap))
using (var font = new Font("Arial", 48, FontStyle.Bold))
using (var stream = new MemoryStream())
{
    g.Clear(Color.White);
    g.DrawString("HELLO 123", font, Brushes.Black, 10, 20);
    bitmap.Save(stream, ImageFormat.Png);
    ocrPng = stream.ToArray();
}
var (ocrText, _) = await new OcrService("en-US")
    .RecognizePngBytesAsync(ocrPng, TimeSpan.FromSeconds(8));
if (!ocrText.Contains("HELLO", StringComparison.OrdinalIgnoreCase)
    || !ocrText.Contains("123", StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException($"OCR failed: '{ocrText}'.");

Console.WriteLine($"VISION_OCR_OK match=(90,60) text={ocrText.ReplaceLineEndings(" ").Trim()}");
