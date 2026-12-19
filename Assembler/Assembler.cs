using System.Text.RegularExpressions;

namespace Yuika6;

public record AssemblyImage(int[] Words, Dictionary<int,int> Lines);

public static class Assembler
{
    public static AssemblyImage Assemble(string source)
    {
        var labels = new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        var lines = new Dictionary<int,int>();
        var words = new List<int>();
        var refs = new List<(int Index, string Label, int Line)>();
        int line = 0;
        FormatException Error(string message) => new($"{line} 行目　{message}");
        foreach (string raw in source.Split('\n'))
        {
            line++;
            string code = raw.Split(';')[0].Trim();
            var label = Regex.Match(code, @"^([\p{L}_]\w*)\s*:");
            if (label.Success)
            {
                if (!labels.TryAdd(label.Groups[1].Value,Alu.Wrap(words.Count)))
                    throw Error("ラベルが重複しています。");
                code = code[label.Length..].Trim();
            }
            if (code.Length == 0) continue;
            var parts = Regex.Split(code, @"\s+", RegexOptions.None);
            string name = parts[0].ToUpperInvariant();
            if (!Enum.GetNames<Op>().Contains(name)) throw Error($"不明な命令 {name}");
            var op = Enum.Parse<Op>(name);
            int count = op switch
            {
                Op.LDI or Op.LDIH or Op.LD or Op.ST or Op.JMP or Op.CALL => 1,
                Op.BR3 => 3,
                _ => 0
            };
            string[] args = parts.Length == 1 ? [] :
                code[parts[0].Length..].Split(',',StringSplitOptions.TrimEntries);
            if (args.Length != count || args.Contains(""))
                throw Error($"{name} の引数は {count} 個です。");
            lines[Alu.Wrap(words.Count)] = line;
            int word = (int)op*27;
            if (op is Op.LDI or Op.LDIH)
            {
                if (!int.TryParse(args[0],out int n) || Math.Abs((long)n)>13)
                    throw Error("即値は -13 ～ 13 の整数です。");
                words.Add(word+n);
            }
            else
            {
                words.Add(word);
                foreach (string arg in args)
                {
                    if (!int.TryParse(arg,out int address))
                        refs.Add((words.Count,arg,line));
                    else if (Math.Abs((long)address)>364)
                        throw Error("番地は -364 ～ 364 の整数です。");
                    words.Add(address);
                }
            }
            if (words.Count>729) throw Error("729 ワードを超えました。");
        }
        if (words.Count==0) throw Error("命令を入力してください。");
        foreach (var r in refs)
        {
            line = r.Line;
            if (!labels.TryGetValue(r.Label,out int address))
                throw Error($"未定義のラベル {r.Label}");
            words[r.Index] = address;
        }
        return new(words.ToArray(),lines);
    }
}
