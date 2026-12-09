namespace CodeTranspiler;

public partial class Form1 : Form
{
    // ---------- Елементи інтерфейсу ----------
    private readonly TextBox _input = new();
    private readonly TextBox _code = new();
    private readonly TextBox _ast = new();
    private readonly TextBox _diag = new();

    private readonly TabControl _tabs = new() { Dock = DockStyle.Fill };
    private readonly TabPage _codeTab = new("Згенерований код");
    private readonly TabPage _astTab = new("AST");
    private readonly TabPage _diagTab = new("Діагностика");

    private readonly ComboBox _from = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 100 };
    private readonly ComboBox _to = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 100 };
    private readonly Button _translateButton = new();
    private readonly Button _copyButton = new();
    private readonly Button _clearButton = new();
    private readonly ToolStripStatusLabel _status = new();

    private string _lastSample = "";

    // Приклади для швидкої перевірки
    private static readonly Dictionary<Lang, string> Samples = new()
    {
        [Lang.Python] = """
            def add(a, b):
                return a + b

            x = add(1, 2) * 3
            y = x / 2
            if x > 5:
                x += 1
            for i in range(3):
                print(i)
            """,
        [Lang.Java] = """
            class Main {
                static int add(int a, int b) { return a + b; }
                public static void main(String[] args) {
                    int x = add(1, 2) * 3;
                    for (int i = 0; i < 3; i++) { x += i; }
                    if (x > 5) { x = 0; } else { x = 1; }
                    System.out.println(x);
                }
            }
            """,
        [Lang.Cpp] = """
            int add(int a, int b) { return a + b; }
            int main() {
                int x = add(1, 2) * 3;
                while (x > 0) { x -= 1; }
                return 0;
            }
            """,
        [Lang.Rust] = """
            fn add(a: i32, b: i32) -> i32 { a + b }
            fn main() {
                let mut x = add(1, 2) * 3;
                if x > 5 { x += 1; } else { x = 0; }
                for i in 0..3 { x += i; }
            }
            """
    };

    public Form1()
    {
        InitializeComponent();
        BuildUi();
    }

    // ---------- Побудова інтерфейсу ----------
    private void BuildUi()
    {
        Text = "Code Transpiler";
        MinimumSize = new Size(900, 520);
        Size = new Size(1200, 700);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 10f);

        // Верхня панель
        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(8),
            WrapContents = false
        };

        foreach (var l in Enum.GetValues<Lang>()) _from.Items.Add(l);
        _from.SelectedItem = Lang.Python;

        foreach (var t in ParserRunner.Targets) _to.Items.Add(t);
        _to.SelectedIndex = 0;

        _translateButton.Text = "Перекласти (Ctrl+Enter)";
        _translateButton.AutoSize = true;
        _translateButton.Click += OnTranslateClick;

        _copyButton.Text = "Копіювати код";
        _copyButton.AutoSize = true;
        _copyButton.Click += OnCopyClick;

        _clearButton.Text = "Очистити";
        _clearButton.AutoSize = true;
        _clearButton.Click += OnClearClick;

        toolbar.Controls.Add(Caption("З:"));
        toolbar.Controls.Add(_from);
        toolbar.Controls.Add(Caption("У:"));
        toolbar.Controls.Add(_to);
        toolbar.Controls.Add(_translateButton);
        toolbar.Controls.Add(_copyButton);
        toolbar.Controls.Add(_clearButton);

        // Поля тексту
        ConfigureTextBox(_input, readOnly: false);
        ConfigureTextBox(_code, readOnly: true);
        ConfigureTextBox(_ast, readOnly: true);
        ConfigureTextBox(_diag, readOnly: true);

        _codeTab.Controls.Add(_code);
        _astTab.Controls.Add(_ast);
        _diagTab.Controls.Add(_diag);
        _tabs.TabPages.AddRange(new[] { _codeTab, _astTab, _diagTab });

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical
        };
        split.Panel1.Controls.Add(WrapWithTitle("Вхідний код", _input));
        split.Panel2.Controls.Add(WrapWithTitle("Результат", _tabs));
        Load += (_, _) => split.SplitterDistance = split.Width / 2;

        // Рядок стану
        var statusStrip = new StatusStrip();
        _status.Text = "Готово";
        statusStrip.Items.Add(_status);

        // Порядок додавання важливий для Dock
        Controls.Add(split);
        Controls.Add(toolbar);
        Controls.Add(statusStrip);

        // Гаряча клавіша
        KeyPreview = true;
        KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.Enter)
            {
                OnTranslateClick(this, EventArgs.Empty);
                e.SuppressKeyPress = true;
            }
        };

        // Приклад коду при зміні мови
        _from.SelectedIndexChanged += OnFromChanged;
        OnFromChanged(this, EventArgs.Empty);
    }

    private static Label Caption(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Padding = new Padding(0, 6, 0, 0)
    };

    private static void ConfigureTextBox(TextBox box, bool readOnly)
    {
        box.Multiline = true;
        box.ScrollBars = ScrollBars.Both;
        box.WordWrap = false;
        box.AcceptsTab = true;
        box.ReadOnly = readOnly;
        box.Font = new Font("Consolas", 11f);
        box.Dock = DockStyle.Fill;
    }

    private static Panel WrapWithTitle(string title, Control content)
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(8, 0, 8, 8)
        };

        var label = new Label
        {
            Text = title,
            Dock = DockStyle.Top,
            Height = 26,
            Font = new Font("Segoe UI", 10f, FontStyle.Bold)
        };

        panel.Controls.Add(content);
        panel.Controls.Add(label);
        return panel;
    }

    private static string Fix(string s) => s.ReplaceLineEndings("\r\n");

    // ---------- Обробники подій ----------
    private void OnFromChanged(object? sender, EventArgs e)
    {
        // підставляємо приклад, лише якщо поле порожнє або там попередній приклад
        if (_input.Text.Length != 0 && _input.Text != _lastSample) return;

        _lastSample = Fix(Samples[(Lang)_from.SelectedItem!]) + "\r\n";
        _input.Text = _lastSample;
    }

    private void OnTranslateClick(object? sender, EventArgs e)
    {
        var from = (Lang)_from.SelectedItem!;
        var to = (string)_to.SelectedItem!;

        var res = ParserRunner.Translate(_input.Text, from, to);

        _code.Text = Fix(res.Code);
        _ast.Text = Fix(res.Ast);

        var diag = new List<string>();
        if (res.Errors.Count > 0)
        {
            diag.Add("Помилки:");
            diag.AddRange(res.Errors);
            diag.Add("");
        }
        if (res.Warnings.Count > 0)
        {
            diag.Add("Попередження:");
            diag.AddRange(res.Warnings);
        }
        _diag.Text = Fix(string.Join("\n", diag));

        int count = res.Errors.Count + res.Warnings.Count;
        _diagTab.Text = count > 0 ? $"Діагностика ({count})" : "Діагностика";

        // якщо коду немає (збій), одразу показуємо діагностику
        _tabs.SelectedTab = res.Code.Length == 0 && res.Errors.Count > 0 ? _diagTab : _codeTab;

        _status.Text = res.Errors.Count > 0
            ? $"Є помилки ({res.Errors.Count}): дивись вкладку Діагностика"
            : res.Warnings.Count > 0
                ? $"Перекладено {from} → {to}, попереджень: {res.Warnings.Count}"
                : $"Перекладено {from} → {to}";
    }

    private void OnCopyClick(object? sender, EventArgs e)
    {
        if (_code.Text.Length == 0) return;
        Clipboard.SetText(_code.Text);
        _status.Text = "Код скопійовано";
    }

    private void OnClearClick(object? sender, EventArgs e)
    {
        _input.Clear();
        _code.Clear();
        _ast.Clear();
        _diag.Clear();
        _diagTab.Text = "Діагностика";
        _status.Text = "Готово";
    }
}