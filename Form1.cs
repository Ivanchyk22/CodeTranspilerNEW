namespace CodeTranspiler;

public partial class Form1 : Form
{
    // ---------- Елементи інтерфейсу ----------
    private readonly TextBox _input = new();
    private readonly TextBox _output = new();
    private readonly Button _parseButton = new();
    private readonly Button _clearButton = new();
    private readonly ComboBox _lang = new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList,
        Width = 120
    };
    private readonly ToolStripStatusLabel _status = new();

    public Form1()
    {
        InitializeComponent();
        BuildUi();
    }

    // ---------- Побудова інтерфейсу ----------
    private void BuildUi()
    {
        Text = "Code Transpiler: перевірка парсера";
        MinimumSize = new Size(800, 500);
        Size = new Size(1100, 650);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 10f);

        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(8),
            WrapContents = false
        };

        _lang.DataSource = Enum.GetValues<Lang>();
        _lang.SelectedItem = Lang.Python;
        toolbar.Controls.Add(_lang);

        _parseButton.Text = "Розібрати (Ctrl+Enter)";
        _parseButton.AutoSize = true;
        _parseButton.Click += OnParseClick;
        toolbar.Controls.Add(_parseButton);

        _clearButton.Text = "Очистити";
        _clearButton.AutoSize = true;
        _clearButton.Click += OnClearClick;
        toolbar.Controls.Add(_clearButton);

        ConfigureTextBox(_input, readOnly: false);
        ConfigureTextBox(_output, readOnly: true);

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical
        };

        split.Panel1.Controls.Add(WrapWithTitle("Вхідний код", _input));
        split.Panel2.Controls.Add(WrapWithTitle("Результат (AST та помилки)", _output));

        Load += (_, _) => split.SplitterDistance = split.Width / 2;

        var statusStrip = new StatusStrip();
        _status.Text = "Готово";
        statusStrip.Items.Add(_status);

        // Порядок додавання важливий для Dock
        Controls.Add(split);
        Controls.Add(toolbar);
        Controls.Add(statusStrip);

        KeyPreview = true;
        KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.Enter)
            {
                OnParseClick(this, EventArgs.Empty);
                e.SuppressKeyPress = true;
            }
        };
    }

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

    // ---------- Обробники подій ----------
    private void OnParseClick(object? sender, EventArgs e)
    {
        var lang = (Lang)_lang.SelectedItem!;
        string result = ParserRunner.Parse(_input.Text, lang);

        _output.Text = result.Replace("\r\n", "\n").Replace("\n", "\r\n");

        _status.Text = result.Contains("Errors:")
            ? "Є помилки: дивись розділ Errors"
            : $"Розібрано без помилок ({lang})";
    }

    private void OnClearClick(object? sender, EventArgs e)
    {
        _input.Clear();
        _output.Clear();
        _status.Text = "Готово";
    }
}