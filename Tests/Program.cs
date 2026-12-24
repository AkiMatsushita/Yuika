using Yuika6;

static void Check(bool ok)
{
    if(!ok) throw new Exception("検証失敗");
}
static Cpu Run(string code)
{
    var cpu=new Cpu(Assembler.Assemble(code).Words);
    while(!cpu.Halted && cpu.Count<1000) cpu.Step();
    Check(cpu.Halted && cpu.Fault == null);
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
var sum=Run("LDI 5\nSWP X\nLDI 0\nloop: ADD X\nDEC X\nBR3 done,done,loop\ndone: ST 100\nHLT");
Check(sum[100]==15 && sum.Count==20);
Check(Run("LDI -13\nLDIH 13\nINC\nHLT").A==339);
Check(Run("LDI 13\nLDIH 13\nINC\nHLT").A==-364);
Check(Run("LDI 2\nSWP X\nLDI 7\nST 363,X\nNEG\nLD 363,X\nHLT")[-364]==7);
var stack=Run("CALL fn\nHLT\nfn: LDI 8\nPUSH\nNEG\nPOP\nRET");
Check(stack.A==8 && stack.SP==364 && stack.PC==3);
Check(Run("LDI -5\nSHR\nSHL\nNEG\nHLT").A==6);
foreach(int x in new[]{-1,0,1})
    Check(Run($"LDI {x}\nCMP X\nBR3 n,z,p\nn: LDI -1\nJMP end\nz: LDI 0\nJMP end\np: LDI 1\nend: HLT").A==x);
foreach(var (op,n) in new[]{("MIN",-4),("MAX",4),("MUL",-4),("SUB",4)})
    Check(Run($"LDI -2\nSWP X\nLDI 2\n{op} X\nHLT").A==n);
var four=Run("LDI 2\nSWP X\nINC Y\nDEC Z\nADD X\nADD A\nADD Y\nSUB Z\nHLT");
Check(four.A==6 && four.X==2 && four.Y==1 && four.Z==-1);
var shifted=Run("INC Z\nSHL Z\nNEG Z\nSHR Z\nPUSH Z\nPOP Y\nHLT");
Check(shifted.Z==-1 && shifted.Y==-1 && shifted.F==-1 && shifted.SP==364);
var cmp=Run("LDI $n\nLDIH $n\nSWP Y\nLDI $N\nLDIH $N\nCMP Y\nHLT");
Check(cmp.F==1 && cmp.A==364 && cmp.Y==-364);
foreach (string reg in new[]{"X","Y","Z"})
{
    var mem=Run($"INC {reg}\nLDI 4\nST 80\nINC\nST 80,{reg}\nLD 80\nST 82\nLD 80,{reg}\nHLT");
    Check(mem[80]==4 && mem[81]==5 && mem[82]==4 && mem.A==5);
}
var data=Run("ORG $nn\ntable: DT $10,-5,$1m,end,table\nORG 0\nLD table\nST $NN\nJMP end\nORG $10\nend: HLT");
Check(data[-364]==27 && data[-363]==-5 && data[-362]==15 && data[-361]==27 && data[-360]==-364 && data[364]==27);
Check(Run("LDI $h\nHLT").A==-8);
for(int n=-364;n<=364;n++)
{
    Check(Assembler.Assemble($"DT ${Alu.Hepta(n)}").Words[0]==n);
    var cpu=new Cpu([n]);
    cpu.Step();
    int op=Alu.High(n), field=Alu.Wrap(n,27);
    bool valid=op switch {
        -11 or -10 => true,
        5 or 6 or 7 or 10 or 11 => field==0,
        >= -9 and <= 4 or 8 or 9 => field is >= 0 and <= 3,
        _ => false
    };
    Check((cpu.Fault==null)==valid);
    if(!valid) Check(cpu.Halted && cpu.Count==0 && cpu.PC==0 && cpu.SP==364);
}
foreach(string bad in new[]{"","JMP missing","LDI 14","BR3 1,2","LD -365","x: INC\nx: HLT","NOPE",
    "SWP","ADD","CMP","INC B","LD 1,A","ST 1,A","JMP 1,X","LDI $00","DT $l","DT $L","DT $000",
    "DT","DT 1,","DT 365","ORG 365","ORG -365","ORG 364\nDT 1,2","ORG 364\nLD 1",
    "DT 0\nORG 0\nHLT","JMP 1\nORG 1\nDT 2","ORG -2\nDT 1,2\nORG -1\nDT 0"})
{
    try { Assembler.Assemble(bad); throw new Exception(bad); }
    catch(FormatException) {}
}
Console.WriteLine("All tests passed");
