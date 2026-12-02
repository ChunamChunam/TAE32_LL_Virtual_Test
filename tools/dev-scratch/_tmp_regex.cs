using System.Diagnostics;
using System.Text.RegexExpressions;
var path = @"D:\Code\12_TAE32_LL_Virtual_Test\SDKContent\Tai-Action.TAE32G58xx_DFP.2.0.0 ReleaseV2.0.0\SDK\Drivers\TAE32G58xx_Driver\LL\tae32g58xx_ll_adc.h";
var sw = Stopwatch.StartNew();
var text = File.ReadAllText(path);
Console.WriteLine($"read {text.Length} chars in {sw.ElapsedMilliseconds}ms");
var re = new Regex(@"#define\s+(?<name>[A-Za-z_][A-Za-z0-9_]*)\s+(?<val>\(?\s*(?:0x[0-9A-Fa-f]+|\d+)(?:UL|U|L)?\s*\)?)", RegexOptions.Compiled);
sw.Restart();
var n = re.Matches(text).Count;
Console.WriteLine($"defines={n} in {sw.ElapsedMilliseconds}ms");
sw.Restart();
var fn = "LL_ADC_AssertPreparingStart";
var fnIdx = text.IndexOf(fn + "(", StringComparison.Ordinal);
Console.WriteLine($"idx={fnIdx} find {sw.ElapsedMilliseconds}ms");
var brace = text.IndexOf('{', fnIdx);
var depth = 0;
int end = -1;
for (var i = brace; i < text.Length; i++) {
  if (text[i]=='{') depth++;
  else if (text[i]=='}') { depth--; if (depth==0) { end=i; break; } }
}
var body = text.Substring(brace, end-brace+1);
Console.WriteLine($"bodyLen={body.Length} extract {sw.ElapsedMilliseconds}ms");
var mod = new Regex(@"MODIFY_REG\s*\(\s*(?<inst>[A-Za-z0-9_]+)\s*->\s*(?<path>[^,]+?)\s*,\s*(?<msk>[^,]+?)\s*,\s*(?<rhs>[^;]+?)\)\s*;", RegexOptions.Compiled|RegexOptions.Singleline|RegexOptions.IgnoreCase);
sw.Restart();
var mc = mod.Matches(body).Count;
Console.WriteLine($"MODIFY_REG matches={mc} in {sw.ElapsedMilliseconds}ms");
var sh = new Regex(@"(?<left>(?:\([^()]*\)|[A-Za-z0-9_]+(?:\s*\([^()]*\))?|\([^()]+\))+)\s*(?<op><<|>>)\s*(?<right>(?:\([^()]*\)|[A-Za-z0-9_]+)+)", RegexOptions.Compiled);
sw.Restart();
var sc = sh.Matches(body).Count;
Console.WriteLine($"Shift matches={sc} in {sw.ElapsedMilliseconds}ms");
