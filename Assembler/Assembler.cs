using System.Text.RegularExpressions;

namespace Yuika6;

public record AssemblyImage(int[] Words, Dictionary<int,int> Lines, int Used);

public static class Assembler
{
    public static AssemblyImage Assemble(string source)
    {
        var labels = new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        var lines = new Dictionary<int,int>();
        var words = new Dictionary<int,int>();
        var refs = new List<(int Address, string Label, int Line)>();
        int line = 0, pc = 0;
        FormatException Error(string message) => new($"{line} 行目　{message}");

        int Number(string token, bool immediate = false)
        {
            int n = 0;
            if (token.StartsWith('$'))
            {
                if (token.Length < 2 || token.Length > (immediate ? 2 : 3))
                    throw Error($"ヘプタの桁数が不正です {token}");
                foreach (char c in token.AsSpan(1))
                {
                    int i = Alu.Digits.IndexOf(c);
                    if (i < 0) throw Error($"ヘプタで使えない文字です {c}");
                    n = 27*n + i-13;
                }
            }
            else if (!int.TryParse(token,out n))
                throw Error($"数値が不正です {token}");
            int max = immediate ? 13 : 364;
            if (n < -max || n > max) throw Error($"{token} は範囲外です（-{max} ～ {max}）。");
            return n;
        }

        int Register(string name, bool index = false)
        {
            int id = name.ToUpperInvariant() switch
            {
                "A" when !index => 0, "X" => 1, "Y" => 2, "Z" => 3,
                _ => throw Error(index ? "修飾には X, Y, Z を指定してください。" :
                                         "レジスタは A, X, Y, Z から選んでください。")
            };
            return id;
        }

        void Emit(int value)
        {
            if (pc > 364) throw Error("配置が 364 番地を超えました。");
            if (!words.TryAdd(pc,value)) throw Error($"{pc} 番地の配置が重複しています。");
            pc++;
        }
        void EmitValue(string token)
        {
            if (Regex.IsMatch(token,@"^[\p{L}_]\w*$"))
            {
                refs.Add((pc,token,line));
                Emit(0);
            }
            else Emit(Number(token));
        }

        foreach (string raw in source.Split('\n'))
        {
            line++;
            string code = raw.Split(';')[0].Trim();
            var label = Regex.Match(code, @"^([\p{L}_]\w*)\s*:");
            if (label.Success)
            {
                if (pc > 364) throw Error("ラベルの番地が範囲外です。");
                if (!labels.TryAdd(label.Groups[1].Value,pc))
                    throw Error("ラベルが重複しています。");
                code = code[label.Length..].Trim();
            }
            if (code.Length == 0) continue;
            string name = Regex.Match(code,@"^\S+").Value.ToUpperInvariant();
            string rest = code[name.Length..].Trim();
            string[] args = rest.Length == 0 ? [] : rest.Split(',',StringSplitOptions.TrimEntries);
            if (args.Contains("")) throw Error("引数が空です。");
            void Require(int min, int max)
            {
                if (args.Length < min || args.Length > max)
                    throw Error($"{name} の引数は {(min == max ? $"{min}" : $"{min}～{max}")} 個です。");
            }

            if (name == "ORG")
            {
                Require(1,1);
                pc = Number(args[0]);
                continue;
            }
            if (name == "DT")
            {
                if (args.Length == 0) throw Error("DT に値を指定してください。");
                foreach (string arg in args) EmitValue(arg);
                continue;
            }
            if (!Enum.GetNames<Op>().Contains(name)) throw Error($"不明な命令 {name}");
            var op = Enum.Parse<Op>(name);
            int word = (int)op*27;
            lines[pc] = line;
            switch (op)
            {
                case Op.LDI: case Op.LDIH:
                    Require(1,1);
                    Emit(word + Number(args[0],true));
                    break;
                case Op.LD: case Op.ST:
                    Require(1,2);
                    Emit(word + (args.Length == 2 ? Register(args[1],true) : 0));
                    EmitValue(args[0]);
                    break;
                case Op.BR3: case Op.JMP: case Op.CALL: case Op.HLT: case Op.RET:
                    int count = op switch { Op.BR3 => 3, Op.JMP or Op.CALL => 1, _ => 0 };
                    Require(count,count);
                    Emit(word);
                    foreach (string arg in args) EmitValue(arg);
                    break;
                default:
                    bool optional = op is Op.INC or Op.DEC or Op.NEG or Op.SHL or Op.SHR or Op.PUSH or Op.POP;
                    Require(optional ? 0 : 1,1);
                    Emit(word + (args.Length == 0 ? 0 : Register(args[0])));
                    break;
            }
        }
        if (words.Count == 0) throw Error("命令またはデータを入力してください。");
        foreach (var r in refs)
        {
            line = r.Line;
            if (!labels.TryGetValue(r.Label,out int address))
                throw Error($"未定義のラベル {r.Label}");
            words[r.Address] = address;
        }
        // Cpu loads sequentially from 0 through 364, then -364 through -1.
        int[] image = new int[729];
        foreach (var (address,value) in words)
            image[address < 0 ? address+729 : address] = value;
        return new(image,lines,words.Count);
    }
}
