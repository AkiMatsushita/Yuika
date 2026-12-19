using Yuika6;

static void Check(bool ok)
{
    if(!ok) throw new Exception("検証失敗");
}
static Cpu Run(string code)
{
    var cpu=new Cpu(Assembler.Assemble(code).Words);
    while(!cpu.Halted && cpu.Count<1000) cpu.Step();
    Check(cpu.Halted);
    return cpu;
}

var symbols=new HashSet<string>();
for(int x=-364;x<=364;x++)
{
    Check(Alu.Trit(x).Aggregate(0,(n,c)=>n*3+"-0+".IndexOf(c)-1)==x);
    Check(symbols.Add(Alu.Hepta(x)));
    for(int y=-364;y<=364;y++)
    {
        Check(Alu.Apply(Op.ADD,x,y)==Alu.Wrap(x+y));
        Check(Alu.Apply(Op.SUB,x,y)==Alu.Wrap(x-y));
    }
}
Check(Alu.Hepta(-364)=="nn" && Alu.Hepta(364)=="NN");
var sum=Run("LDI 5\nSWP\nLDI 0\nloop: ADD\nSWP\nDEC\nSWP\nBR3 done,done,loop\ndone: ST 100\nHLT");
Check(sum[100]==15);
Check(Run("LDI -13\nLDIH 13\nINC\nHLT").A==339);
Check(Run("LDI 13\nLDIH 13\nINC\nHLT").A==-364);
Check(Run("LDI 2\nSWP\nLDI 7\nST 363\nNEG\nLD 363\nHLT")[-364]==7);
var stack=Run("CALL fn\nHLT\nfn: LDI 8\nPUSH\nNEG\nPOP\nRET");
Check(stack.A==8 && stack.SP==364 && stack.PC==3);
Check(Run("LDI -5\nSHR\nSHL\nNEG\nHLT").A==6);
foreach(int x in new[]{-1,0,1})
    Check(Run($"LDI {x}\nCMP\nBR3 n,z,p\nn: LDI -1\nJMP end\nz: LDI 0\nJMP end\np: LDI 1\nend: HLT").A==x);
foreach(var (op,n) in new[]{("MIN",-4),("MAX",4),("MUL",-4),("SUB",4)})
    Check(Run($"LDI -2\nSWP\nLDI 2\n{op}\nHLT").A==n);
foreach(string bad in new[]{"","JMP missing","LDI 14","BR3 1,2","LD -365","x: INC\nx: HLT","NOPE"})
{
    try { Assembler.Assemble(bad); throw new Exception(bad); }
    catch(FormatException) {}
}
Console.WriteLine("All tests passed");
