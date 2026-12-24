namespace Yuika6;

public enum Op
{
    LDI = -11, LDIH, LD, ST, SWP, ADD, SUB, INC, DEC, NEG, MIN, MAX,
    MUL, SHL, SHR, CMP, BR3, JMP, HLT, PUSH, POP, CALL, RET
}

public static class Alu
{
    public static int Wrap(int n, int size = 729) =>
        ((n % size + size / 2 + size) % size) - size / 2;

    public static int Digit(int n) => Wrap(n, 3);
    public static int High(int n) => (n - Wrap(n, 27)) / 27;

    public const string Digits = "nmkjihgfedcba0123456789JKMN";
    public static string Hepta(int n)
    {
        return $"{Digits[High(n)+13]}{Digits[Wrap(n,27)+13]}";
    }

    public static string Trit(int n)
    {
        var chars = new char[6];
        for (int i = 5; i >= 0; i--)
        {
            int d = Digit(n);
            chars[i] = "-0+"[d+1];
            n = (n-d)/3;
        }
        return new string(chars);
    }

    public static (int Sum, int Carry) AddDigit(int a, int b, int carry = 0)
    {
        int total = a+b+carry, sum = Digit(total);
        return (sum, (total-sum)/3);
    }

    public static int Apply(Op op, int a, int b)
    {
        int result = 0, carry = 0;
        for (int place = 1; place < 729; place *= 3)
        {
            int x = Digit(a), y = Digit(b);
            (int sum, carry) = op switch
            {
                Op.MIN => (Math.Min(x,y), 0),
                Op.MAX => (Math.Max(x,y), 0),
                Op.MUL => (x*y, 0),
                Op.SUB => AddDigit(x,-y,carry),
                Op.ADD => AddDigit(x,y,carry),
                _ => throw new ArgumentException(nameof(op))
            };
            result += sum * place;
            a = (a-x)/3;
            b = (b-y)/3;
        }
        return result;
    }
}

public sealed class Cpu
{
    readonly int[] memory = new int[729];
    readonly int[] registers = new int[4];
    public int A { get => registers[0]; private set => registers[0] = value; }
    public int X => registers[1];
    public int Y => registers[2];
    public int Z => registers[3];
    public string? Fault { get; private set; }
    public int PC { get; private set; }
    public int SP { get; private set; } = 364;
    public int F { get; private set; }
    public long Count { get; private set; }
    public bool Halted { get; private set; }
    public int this[int address] => memory[Alu.Wrap(address)+364];

    public Cpu(IEnumerable<int> program)
    {
        int address = 0;
        foreach (int word in program)
        {
            if (address >= 729 || Math.Abs((long)word)>364)
                throw new ArgumentOutOfRangeException(nameof(program));
            Store(address++, word);
        }
    }

    void Store(int address, int value) => memory[Alu.Wrap(address)+364] = value;
    int Fetch()
    {
        int value = this[PC];
        PC = Alu.Wrap(PC+1);
        return value;
    }
    void Push(int value)
    {
        Store(SP,value);
        SP = Alu.Wrap(SP-1);
    }
    int Pop() => this[SP = Alu.Wrap(SP+1)];
    void Result(int value, int target = 0)
    {
        registers[target] = Alu.Wrap(value);
        F = Math.Sign(registers[target]);
    }

    public void Step()
    {
        if (Halted) return;
        int word = this[PC], field = Alu.Wrap(word,27);
        var op = (Op)Alu.High(word);
        bool valid = op switch
        {
            Op.LDI or Op.LDIH => true,
            Op.BR3 or Op.JMP or Op.HLT or Op.CALL or Op.RET => field == 0,
            _ => Enum.IsDefined(op) && field is >= 0 and <= 3
        };
        if (!valid)
        {
            Fault = $"番地 {PC} で停止　未定義命令またはオペランド {Alu.Hepta(word)}";
            Halted = true;
            return;
        }

        Fetch();
        int operand = op is Op.LDI or Op.LDIH ? field : registers[field];
        switch (op)
        {
            case Op.LDI: A = operand; break;
            case Op.LDIH: A = operand*27 + Alu.Wrap(A,27); break;
            case Op.LD: A = this[Fetch() + (field == 0 ? 0 : operand)]; break;
            case Op.ST: Store(Fetch() + (field == 0 ? 0 : operand),A); break;
            case Op.SWP: registers[field] = A; A = operand; break;
            case Op.ADD: case Op.SUB: case Op.MIN: case Op.MAX: case Op.MUL:
                Result(Alu.Apply(op,A,operand)); break;
            case Op.INC: Result(Alu.Apply(Op.ADD,operand,1),field); break;
            case Op.DEC: Result(Alu.Apply(Op.SUB,operand,1),field); break;
            case Op.NEG: Result(-operand,field); break;
            case Op.SHL: Result(operand*3,field); break;
            case Op.SHR: Result((operand-Alu.Digit(operand))/3,field); break;
            case Op.CMP: F = Math.Sign(A-operand); break;
            case Op.BR3: PC = this[PC+1+F]; break;
            case Op.JMP: PC = Fetch(); break;
            case Op.HLT: Halted = true; break;
            case Op.PUSH: Push(operand); break;
            case Op.POP: registers[field] = Pop(); break;
            case Op.CALL:
                int dest = Fetch();
                Push(PC);
                PC = dest;
                break;
            case Op.RET: PC = Pop(); break;
        }
        Count++;
    }
}
