using Yuika6;

internal class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MonitorForm());
    }
}

sealed class MonitorForm : Form
{
    readonly RichTextBox editor = new()
    {
        Font = new Font("Consolas",13), BorderStyle = BorderStyle.None,
        AcceptsTab = true, WordWrap = false, HideSelection = false,
        DetectUrls = false, Dock = DockStyle.Fill,
        Text = """
            ; 1 ～ 5 の合計を計算
            ; 結果を 100 番地へ保存
                LDI  5
                SWP  X
                LDI  0

            loop:
                ADD  X
                DEC  X
                BR3  done, done, loop

            done:
                ST   100
                HLT
            """
    };
    readonly DataGridView regs = Grid("レジスタ"), ram = Grid("番地");
    readonly Label status = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
    readonly NumericUpDown address = new() { Minimum=-364, Maximum=364, Width=80 };
    readonly CheckBox follow = new() { Text="PC を追跡", AutoSize=true, Checked=true, Padding=new Padding(0,4,0,0) };
    readonly System.Windows.Forms.Timer timer = new() { Interval=100 };
    readonly Button run;
    AssemblyImage? image;
    Cpu cpu = new([]);

    static readonly Color teal = Color.FromArgb(0,112,105);
    static DataGridView Grid(string first)
    {
        var grid = new DataGridView
        {
            Dock=DockStyle.Fill, ReadOnly=true, AllowUserToAddRows=false,
            AllowUserToDeleteRows=false, AllowUserToResizeRows=false,
            RowHeadersVisible=false, MultiSelect=false, BorderStyle=BorderStyle.None,
            BackgroundColor=Color.White, CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal,
            GridColor=Color.FromArgb(231,236,240), EnableHeadersVisualStyles=false,
            AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,
            SelectionMode=DataGridViewSelectionMode.FullRowSelect,
            ColumnHeadersHeight=32, RowTemplate={ Height=29 },
            ColumnHeadersDefaultCellStyle={ BackColor=Color.FromArgb(224,233,239) },
            DefaultCellStyle={ Font=new Font("Consolas",12), SelectionBackColor=teal,
                SelectionForeColor=Color.White, Alignment=DataGridViewContentAlignment.MiddleCenter }
        };
        foreach (string title in new[]{first,"平衡三進","10 進","ヘプタ"})
        {
            int col = grid.Columns.Add(title,title);
            grid.Columns[col].SortMode=DataGridViewColumnSortMode.NotSortable;
            grid.Columns[col].HeaderCell.Style.Alignment=DataGridViewContentAlignment.MiddleCenter;
        }
        return grid;
    }

    public MonitorForm()
    {
        Text="結香6-CPU v0.2.0   |   平衡三進法エミュレータ";
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Font=new Font("Yu Gothic UI",10);
        BackColor=Color.FromArgb(242,246,248);
        ForeColor=Color.FromArgb(29,48,68);
        StartPosition=FormStartPosition.CenterScreen;
        MinimumSize=new Size(920,620);
        ClientSize=new Size(1080,760);
        var layout=new TableLayoutPanel { Dock=DockStyle.Fill, Padding=new Padding(14), ColumnCount=2, RowCount=6 };
        Controls.Add(layout);
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,45));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,55));
        foreach(int h in new[]{56,36,248,46,0,42})
            layout.RowStyles.Add(h==0 ? new RowStyle(SizeType.Percent,100) : new RowStyle(SizeType.Absolute,h));
        var tools=new FlowLayoutPanel { Dock=DockStyle.Fill };
        layout.Controls.Add(tools,0,0);
        layout.SetColumnSpan(tools,2);
        tools.Controls.Add(new PictureBox { Image=Icon?.ToBitmap(), SizeMode=PictureBoxSizeMode.Zoom, Size=new Size(36,36) });
        tools.Controls.Add(Title("結香6-CPU"));
        tools.Controls.Add(ActionButton("アセンブル",Assemble));
        tools.Controls.Add(ActionButton("ステップ",()=>Advance(1)));
        run=ActionButton("▶  実行",()=>{
            if(timer.Enabled) Pause();
            else if(Ready()) { timer.Start(); run!.Text="Ⅱ  一時停止"; ShowState("実行中"); }
        });
        tools.Controls.Add(run);
        tools.Controls.Add(ActionButton("リセット",ResetCpu));
        var speed=new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList, Width=122, Margin=new Padding(8,9,0,0) };
        speed.Items.AddRange(["1 命令/秒","10 命令/秒","100 命令/秒","高速"]);
        speed.SelectedIndex=1;
        speed.SelectedIndexChanged+=(_,_)=>timer.Interval=speed.SelectedIndex==0 ? 1000 : 100;
        tools.Controls.Add(speed);
        var guide=ActionButton("ヘルプ",ShowHelp);
        guide.Width=76;
        tools.Controls.Add(guide);
        tools.AutoScroll=true;
        tools.WrapContents=false;
        HelpRequested+=(_,e)=>{ e.Handled=true; ShowHelp(); };
        timer.Tick+=(_,_)=>Advance(new[]{1,1,10,10000}[speed.SelectedIndex]);
        layout.Controls.Add(Title("アセンブリ"),0,1);
        layout.Controls.Add(Title("レジスタ"),1,1);
        var panel=new Panel { Dock=DockStyle.Fill, Padding=new Padding(14), BackColor=Color.White };
        panel.Controls.Add(editor);
        layout.Controls.Add(panel,0,2);
        layout.SetRowSpan(panel,3);
        layout.Controls.Add(regs,1,2);
        var nav=new FlowLayoutPanel { Dock=DockStyle.Fill };
        nav.Controls.AddRange([Title("メモリ"),address,ActionButton("移動",()=>{
            follow.Checked=false;
            FocusAddress((int)address.Value);
        }),follow]);
        layout.Controls.Add(nav,1,3);
        layout.Controls.Add(ram,1,4);
        layout.Controls.Add(status,0,5);
        layout.SetColumnSpan(status,2);
        foreach(string key in new[]{"A","X","Y","Z","PC","SP","F"}) regs.Rows.Add(key);
        for(int i=-364;i<=364;i++) ram.Rows.Add(i.ToString());
        editor.TextChanged+=(_,_)=>{
            image=null;
            if(timer.Enabled) Pause();
            status.Text="編集済み　｜　実行時に再アセンブルします。表示値は編集前の状態です。";
        };
        Shown+=(_,_)=>Assemble();
        FormClosed+=(_,_)=>timer.Dispose();
    }

    static Label Title(string text) => new() { Text=text, AutoSize=true,
        Font=new Font("Yu Gothic UI",12,FontStyle.Bold), Padding=new Padding(0,4,12,0) };
    static Button ActionButton(string text, Action action)
    {
        var button=new Button { Text=text, Width=112, Height=35, BackColor=teal,
            ForeColor=Color.White, FlatStyle=FlatStyle.Flat, FlatAppearance={BorderSize=0} };
        button.Click+=(_,_)=>action();
        return button;
    }

    void ShowHelp()
    {
        using var stream=typeof(MonitorForm).Assembly.GetManifestResourceStream("Help.md")!;
        using var reader=new StreamReader(stream);
        var text=reader.ReadToEnd();
        int start=text.IndexOf("## 三方向",StringComparison.Ordinal);
        int end=text.IndexOf("## ソースから",StringComparison.Ordinal);
        if(start>=0 && end>start) text=text[start..end];
        var help=new Form { Text="結香6-CPU　アセンブリガイド", Size=new Size(820,650),
            StartPosition=FormStartPosition.CenterParent };
        help.Controls.Add(new RichTextBox {
            Dock=DockStyle.Fill, ReadOnly=true, BackColor=Color.White,
            Font=new Font("Yu Gothic UI",11),
            Text=string.Join(Environment.NewLine,text.Split('\n')
                .Where(line=>!line.StartsWith("```") && !line.StartsWith("|-") && !line.StartsWith("|:"))
                .Select(line=>line.TrimEnd().TrimStart('#').Replace("`","").Replace("**","")
                    .Trim('|').Replace("|","    ")))
        });
        help.Show(this);
    }

    void Pause()
    {
        timer.Stop();
        run.Text="▶  実行";
        ShowState("一時停止");
    }
    void Assemble()
    {
        Pause();
        try
        {
            image=Assembler.Assemble(editor.Text);
            ResetCpu();
        }
        catch(FormatException ex) { image=null; status.Text=ex.Message; }
    }
    void ResetCpu()
    {
        if(image==null) { Assemble(); return; }
        Pause();
        cpu=new Cpu(image.Words);
        ShowState($"準備完了　{image.Used} トライト");
    }
    bool Ready()
    {
        if(image==null) Assemble();
        if(cpu.Halted) status.Text="停止済みです。リセットで先頭に戻ります。";
        return image!=null && !cpu.Halted;
    }
    void Advance(int steps)
    {
        if(!Ready()) return;
        while(steps-->0 && !cpu.Halted) cpu.Step();
        if(cpu.Halted) Pause();
        ShowState(cpu.Fault ?? (cpu.Halted ? "HLT 停止" : timer.Enabled ? "実行中" : "ステップ完了"));
    }
    void FocusAddress(int n)
    {
        ram.CurrentCell=ram[0,n+364];
        ram.FirstDisplayedScrollingRowIndex=Math.Max(0,n+362);
    }
    static void Display(DataGridViewRow row,int n,bool flag=false)
    {
        if(Equals(row.Cells[2].Value,n)) return;
        row.Cells[1].Value=flag ? Alu.Trit(n)[5..] : Alu.Trit(n);
        row.Cells[2].Value=n;
        row.Cells[3].Value=flag ? Alu.Hepta(n)[1..] : Alu.Hepta(n);
    }
    void ShowState(string message)
    {
        int[] values=[cpu.A,cpu.X,cpu.Y,cpu.Z,cpu.PC,cpu.SP,cpu.F];
        for(int i=0;i<values.Length;i++) Display(regs.Rows[i],values[i],i==6);
        regs.ClearSelection();
        for(int i=-364;i<=364;i++) Display(ram.Rows[i+364],cpu[i]);
        if(follow.Checked) FocusAddress(cpu.PC);
        status.Text=$"{message}　｜　{cpu.Count:N0} 命令　｜　PC = {cpu.PC}";
        if(!cpu.Halted && image!=null && image.Lines.TryGetValue(cpu.PC,out int line))
        {
            status.Text+=$"　｜　次は {line} 行目";
            editor.Select(editor.GetFirstCharIndexFromLine(line-1),editor.Lines[line-1].Length);
            editor.ScrollToCaret();
        }
    }
}
