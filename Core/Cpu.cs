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

    public static string Hepta(int n)
    {
        const string digits = "nmkjihgfedcba0123456789JKMN";
        return $"{digits[High(n)+13]}{digits[Wrap(n,27)+13]}";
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
    public int A { get; private set; }
    public int B { get; private set; }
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
    void Result(int value)
    {
        A = Alu.Wrap(value);
        F = Math.Sign(A);
    }

    public void Step()
    {
        if (Halted) return;
        int word = this[PC], imm = Alu.Wrap(word,27);
        var op = (Op)Alu.High(word);
        if (!Enum.IsDefined(op))
            throw new InvalidOperationException($"番地 {PC} に未定義命令 {Alu.Hepta(word)} があります。");
        Fetch();
        switch (op)
        {
            case Op.LDI: A = imm; break;
            case Op.LDIH: A = imm*27 + Alu.Wrap(A,27); break;
            case Op.LD: A = this[Fetch()+B]; break;
            case Op.ST: Store(Fetch()+B,A); break;
            case Op.SWP: (A,B) = (B,A); break;
            case Op.ADD: case Op.SUB: case Op.MIN: case Op.MAX: case Op.MUL:
                Result(Alu.Apply(op,A,B)); break;
            case Op.INC: Result(Alu.Apply(Op.ADD,A,1)); break;
            case Op.DEC: Result(Alu.Apply(Op.SUB,A,1)); break;
            case Op.NEG: Result(-A); break;
            case Op.SHL: Result(A*3); break;
            case Op.SHR: Result((A-Alu.Digit(A))/3); break;
            case Op.CMP: F = Math.Sign(A-B); break;
            case Op.BR3: PC = this[PC+1+F]; break;
            case Op.JMP: PC = Fetch(); break;
            case Op.HLT: Halted = true; break;
            case Op.PUSH: Push(A); break;
            case Op.POP: A = Pop(); break;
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
