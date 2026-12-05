using System.Diagnostics;

namespace WoopBooth;

internal sealed class OperatorForm : Form
{
    internal static readonly Color Ink = GuestStyle.Ink;
    internal static readonly Color Accent = Color.FromArgb(44, 94, 70);
    private static readonly Color Paper = Color.FromArgb(241, 245, 239);
    private static readonly Color Edge = Color.FromArgb(199, 212, 202);
    private static readonly Color Muted = Color.FromArgb(78, 99, 86);
    private static readonly Color Sidebar = Color.FromArgb(32, 46, 39);
    private readonly EventStore store;
    private readonly ListBox events = new() { Dock = DockStyle.Fill, IntegralHeight = false, BorderStyle = BorderStyle.None, AccessibleName = "Événements" };
    private readonly ListBox sessions = new() { Dock = DockStyle.Fill, IntegralHeight = false, BorderStyle = BorderStyle.None, AccessibleName = "Sessions enregistrées" };
    private readonly TextBox name = new() { MaxLength = 100, Dock = DockStyle.Top };
    private readonly ComboBox layout = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top };
    private readonly ComboBox camera = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top };
    private readonly NumericUpDown first = Seconds(3, 60), next = Seconds(3, 60), review = Seconds(0, 30);
    private readonly PictureBox preview = new() { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.FromArgb(33, 45, 37),
        AccessibleName = "Aperçu du montage" };
    private readonly Label caption = new() { AutoSize = true, Text = "Aucun cadre" };
    private readonly Label status = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
    private readonly Label eventLabel = new()
    {
        Dock = DockStyle.Fill, TextAlign = ContentAlignment.BottomLeft, AutoEllipsis = true, Text = "Nouvel événement",
        Font = new Font("Segoe UI", 24, FontStyle.Bold),
    };
    private readonly Label saveState = DetailLabel();
    private readonly Label previewTitle = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
        Font = new Font("Segoe UI", 15, FontStyle.Bold) };
    private readonly Label previewDetail = DetailLabel();
    private readonly Label sessionCount = DetailLabel();
    private readonly Panel pageHost = new() { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 13, 0) };
    private readonly Control[] pages = new Control[4];
    private readonly Button[] sectionButtons = new Button[4];
    private Button printSession = null!, viewAnimation = null!, openSession = null!;
    private int section;
    private readonly CheckBox gifEnabled = new() { Text = "Créer un GIF des poses", AutoSize = true };
    private readonly CheckBox gifReverse = new() { Text = "Lecture aller-retour", AutoSize = true };
    private readonly NumericUpDown gifDelay = new() { Minimum = 100, Maximum = 3000, Increment = 50, Value = 600, Dock = DockStyle.Top };
    private BoothEvent? item;
    private string? pendingOverlay;
    private PhotoZone[]? zones;
    private PrintProfile printing = new();
    private ResultOptions resultOptions = ResultOptions.Default;
    private TextLayer[] textLayers = [];
    private bool loading;
    private bool dirty;

    public OperatorForm(EventStore store)
    {
        this.store = store;
        Text = "WoopBooth";
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Font;
        Font = new Font("Segoe UI", 10);
        MinimumSize = new Size(960, 680);
        Size = new Size(1280, 820);
        KeyPreview = true;
        BackColor = Paper;
        ForeColor = Ink;
        layout.Items.AddRange(["Une photo", "Deux photos", "Trois photos"]);
        camera.Items.AddRange(["Simulation", "Webcam 1", "Webcam 2", "Webcam 3", "Webcam 4"]);

        var shell = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 224));
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(shell);
        shell.Controls.Add(CreateEventsPanel(), 0, 0);

        var main = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4,
            Margin = Padding.Empty, Padding = new Padding(26, 18, 26, 7) };
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 83));
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        main.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        shell.Controls.Add(main, 1, 0);
        main.Controls.Add(CreateHeader(), 0, 0);
        main.Controls.Add(CreateNavigation(), 0, 1);

        var workspace = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        workspace.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        workspace.Controls.Add(pageHost, 0, 0);
        workspace.Controls.Add(CreatePreviewPanel(), 1, 0);
        main.Controls.Add(workspace, 0, 2);
        main.Controls.Add(status, 0, 3);

        WireEditor();
        RefreshEvents(null);
    }

    private Control CreateHeader()
    {
        var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Margin = Padding.Empty };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        header.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        header.Controls.Add(eventLabel, 0, 0);
        header.Controls.Add(saveState, 0, 1);
        var actions = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, Dock = DockStyle.Fill,
            AutoSize = true, WrapContents = false, Margin = new Padding(12, 12, 0, 0) };
        actions.Controls.Add(HeaderButton("Enregistrer", SaveEditor, 113));
        actions.Controls.Add(HeaderButton("Lancer la borne", StartBooth, 150, primary: true));
        header.Controls.Add(actions, 1, 0);
        header.SetRowSpan(actions, 2);
        return header;
    }

    private Button HeaderButton(string text, System.Action action, int width, bool primary = false)
    {
        var button = Action(text, action, primary);
        button.AutoSize = false;
        button.Dock = DockStyle.None;
        button.Size = new Size(width, 43);
        return button;
    }

    private Control CreateEventsPanel()
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, BackColor = Ink,
            Padding = new Padding(15, 21, 15, 16), Margin = Padding.Empty };
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 66));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        panel.Controls.Add(Heading("WoopBooth", 22, GuestStyle.Lime), 0, 0);
        panel.Controls.Add(Heading("Événements", 13, GuestStyle.Paper), 0, 1);
        panel.Controls.Add(events, 0, 2);
        ConfigureList(events, dark: true);
        panel.Controls.Add(SideButton("+  Nouvel événement", () =>
        {
            if (!ConfirmSwitch()) return;
            loading = true;
            try { events.ClearSelected(); }
            finally { loading = false; }
            LoadEditor(null);
            ShowSection(0);
            name.Focus();
        }), 0, 3);

        var menu = new ContextMenuStrip();
        menu.Items.Add("Importer un événement…", null, (_, _) => Run(() =>
        {
            if (ConfirmSwitch()) ImportEvent();
        }));
        var duplicate = menu.Items.Add("Dupliquer l’événement", null, (_, _) => Run(DuplicateEvent));
        var export = menu.Items.Add("Exporter les réglages…", null, (_, _) => Run(ExportEvent));
        var folder = menu.Items.Add("Ouvrir le dossier", null, (_, _) => Run(() =>
        {
            if (item is not null) OpenFolder(store.EventDirectory(item.Id));
        }));
        menu.Opening += (_, _) => duplicate.Enabled = export.Enabled = folder.Enabled = item is not null;
        var manage = SideButton("Gérer les événements…", () => { });
        manage.Click += (_, _) => menu.Show(manage, new Point(0, manage.Height));
        manage.ContextMenuStrip = menu;
        panel.Controls.Add(manage, 0, 4);
        return panel;
    }

    private Control CreateNavigation()
    {
        string[] labels = ["Capture", "Montage", "Sortie", "Sessions"];
        var nav = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, WrapContents = false };
        for (int i = 0; i < labels.Length; i++)
        {
            int index = i;
            sectionButtons[i] = Action(labels[i], () => ShowSection(index));
            sectionButtons[i].Dock = DockStyle.None;
            sectionButtons[i].AutoSize = false;
            sectionButtons[i].Size = new Size(104, 39);
            sectionButtons[i].Margin = new Padding(0, 3, 8, 0);
            nav.Controls.Add(sectionButtons[i]);
        }

        pages[0] = CreateCapturePage();
        pages[1] = CreateMontagePage();
        pages[2] = CreateOutputPage();
        pages[3] = CreateSessionsPage();
        return nav;
    }

    private Control CreateCapturePage()
    {
        var panel = SettingsPage();
        AddHeading(panel, "Préparer la capture");
        AddField(panel, "Nom de l’événement", name);
        AddField(panel, "Source photo", camera);
        AddHeading(panel, "Compte à rebours", small: true);
        var timings = Columns(3);
        AddCompactField(timings, 0, "1re pose", first);
        AddCompactField(timings, 1, "Suivantes", next);
        AddCompactField(timings, 2, "Revue photo", review);
        AddRow(panel, timings, 65);
        AddHint(panel, "Durées en secondes. Une revue à 0 passe directement à la pose suivante.");
        return panel;
    }

    private Control CreateMontagePage()
    {
        var panel = SettingsPage();
        AddHeading(panel, "Composer le montage");
        AddField(panel, "Disposition", layout);
        AddAction(panel, "Modifier les zones photo", EditZones);
        AddAction(panel, "Calques de texte", EditTextLayers);
        AddHeading(panel, "Cadre transparent", small: true);
        AddRow(panel, caption, 27);
        AddAction(panel, "Importer un PNG…", ImportOverlay);
        AddAction(panel, "Retirer le cadre", () =>
        {
            if (Overlay is null) return;
            pendingOverlay = null;
            if (item is not null) item = item with { OverlayFile = null };
            MarkDirty();
            RenderPreview();
        });
        return panel;
    }

    private Control CreateOutputPage()
    {
        var panel = SettingsPage();
        AddHeading(panel, "Choisir les sorties");
        AddAction(panel, "Impression · réglages et test", ConfigurePrinting);
        AddAction(panel, "Résultat invité · boutons Imprimer et QR", ConfigureResult);
        AddHeading(panel, "Animation", small: true);
        AddRow(panel, gifEnabled, 36);
        AddField(panel, "Durée par image GIF (ms)", gifDelay);
        AddRow(panel, gifReverse, 36);
        return panel;
    }

    private Control CreateSessionsPage()
    {
        var panel = Card(5);
        panel.Margin = new Padding(0, 0, 12, 0);
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 29));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        panel.Controls.Add(Heading("Sessions enregistrées", 15), 0, 0);
        panel.Controls.Add(sessionCount, 0, 1);
        ConfigureList(sessions, dark: false);
        panel.Controls.Add(sessions, 0, 2);
        var tools = Columns(2);
        tools.RowCount = 1;
        tools.RowStyles.Clear();
        tools.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        tools.Controls.Add(printSession = Action("Réimprimer", PrintSelectedSession), 0, 0);
        tools.Controls.Add(viewAnimation = Action("Voir le GIF", ViewSelectedAnimation), 1, 0);
        panel.Controls.Add(tools, 0, 3);
        panel.Controls.Add(openSession = Action("Ouvrir les fichiers", () =>
        {
            if (sessions.SelectedItem is BoothSession selected) OpenFolder(selected.Directory);
        }), 0, 4);
        return panel;
    }

    private Control CreatePreviewPanel()
    {
        var panel = Card(3);
        panel.Margin = Padding.Empty;
        panel.Padding = new Padding(16);
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 37));
        panel.Controls.Add(previewTitle, 0, 0);
        panel.Controls.Add(preview, 0, 1);
        panel.Controls.Add(previewDetail, 0, 2);
        return panel;
    }

    private void ShowSection(int index)
    {
        section = index;
        for (int i = 0; i < pages.Length; i++)
        {
            if (!pageHost.Controls.Contains(pages[i])) pageHost.Controls.Add(pages[i]);
            pages[i].Visible = i == index;
            sectionButtons[i].BackColor = i == index ? Accent : Color.White;
            sectionButtons[i].ForeColor = i == index ? Color.White : Ink;
            sectionButtons[i].FlatAppearance.MouseOverBackColor = i == index ? Accent : Paper;
        }
        pages[index].BringToFront();
        if (index == 3)
        {
            if (sessions.SelectedIndex < 0 && sessions.Items.Count > 0) sessions.SelectedIndex = 0;
            RenderSession();
        }
        else RenderPreview();
    }

    private void WireEditor()
    {
        events.SelectedIndexChanged += (_, _) =>
        {
            if (loading || events.SelectedItem is not BoothEvent selected || selected.Id == item?.Id) return;
            Run(() =>
            {
                if (ConfirmSwitch()) LoadEditor(selected);
                else
                {
                    loading = true;
                    try { events.SelectedIndex = events.Items.Cast<BoothEvent>().ToList().FindIndex(entry => entry.Id == item?.Id); }
                    finally { loading = false; }
                }
            });
        };
        layout.SelectedIndexChanged += (_, _) =>
        {
            if (loading) return;
            zones = null;
            MarkDirty();
            Run(RenderPreview);
        };
        name.TextChanged += (_, _) => { UpdateHeader(); MarkDirty(); };
        camera.SelectedIndexChanged += (_, _) => MarkDirty();
        foreach (NumericUpDown field in new[] { first, next, review, gifDelay })
            field.ValueChanged += (_, _) => MarkDirty();
        gifEnabled.CheckedChanged += (_, _) =>
        {
            gifDelay.Enabled = gifReverse.Enabled = gifEnabled.Checked;
            MarkDirty();
        };
        gifReverse.CheckedChanged += (_, _) => MarkDirty();
        sessions.SelectedIndexChanged += (_, _) => { if (!loading && section == 3) Run(RenderSession); };
        sessions.DoubleClick += (_, _) => Run(() =>
        {
            if (sessions.SelectedItem is BoothSession selected) OpenFolder(selected.Directory);
        });
        KeyDown += (_, args) =>
        {
            System.Action? command = args.KeyCode switch
            {
                Keys.P when args.Control => PrintSelectedSession,
                Keys.S when args.Control => SaveEditor,
                Keys.F5 => StartBooth,
                _ => null,
            };
            if (command is null) return;
            args.SuppressKeyPress = true;
            Run(command);
        };
    }

    private void RenderSession()
    {
        var selected = sessions.SelectedItem as BoothSession;
        bool hasGif = selected is not null && File.Exists(selected.Animation);
        printSession.Enabled = openSession.Enabled = selected is not null;
        viewAnimation.Enabled = hasGif;
        previewTitle.Text = selected is null ? "Aucune session à afficher" : "Montage de la session";
        previewDetail.Text = selected is null ? "Les montages apparaîtront ici après la première prise." :
            hasGif ? $"{selected}  ·  JPEG + GIF" : $"{selected}  ·  JPEG";
        ReplaceImage(preview, selected is null ? null : PhotoLayout.LoadImage(selected.Montage));
    }

    private void ViewSelectedAnimation()
    {
        if (sessions.SelectedItem is not BoothSession selected || !File.Exists(selected.Animation)) return;
        using var animation = new AnimationPreviewForm(selected.Animation);
        animation.ShowDialog(this);
    }

    private static void OpenFolder(string path) =>
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });

    private void MarkDirty()
    {
        if (loading) return;
        dirty = true;
        UpdateHeader();
    }

    private void UpdateHeader()
    {
        eventLabel.Text = string.IsNullOrWhiteSpace(name.Text) ? "Nouvel événement" : name.Text.Trim();
        saveState.Text = dirty ? "Modifications à enregistrer" : item is null ? "Événement en préparation" : "Réglages enregistrés";
        saveState.ForeColor = dirty ? Color.FromArgb(141, 72, 15) : Accent;
    }

    private bool ConfirmSwitch()
    {
        if (!dirty) return true;
        DialogResult answer = MessageBox.Show(this, "Quitter ces réglages sans enregistrer les modifications ?", "Modifications en cours",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
        return answer == DialogResult.Yes;
    }

    protected override void OnFormClosing(FormClosingEventArgs args)
    {
        if (args.CloseReason == CloseReason.UserClosing && !ConfirmSwitch()) args.Cancel = true;
        base.OnFormClosing(args);
    }

    private void RefreshEvents(Guid? id)
    {
        var all = store.ReadEvents().OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
        loading = true;
        try
        {
            events.Items.Clear();
            events.Items.AddRange(all);
            events.SelectedItem = id.HasValue ? all.FirstOrDefault(e => e.Id == id) : all.FirstOrDefault();
        }
        finally { loading = false; }
        LoadEditor(events.SelectedItem as BoothEvent);
    }

    private void LoadEditor(BoothEvent? selected)
    {
        loading = true;
        try
        {
            item = selected;
            pendingOverlay = null;
            zones = item?.Zones;
            printing = item?.Printing ?? new PrintProfile();
            resultOptions = item?.Result is { } result && result.IsValid() ? result : ResultOptions.Default;
            textLayers = item?.TextLayers?.Where(layer => layer is { IsValid: true }).Take(12).ToArray() ?? [];
            var gif = item?.Gif is { } options && options.IsValid() ? options : new GifOptions();
            gifEnabled.Checked = gif.Enabled;
            gifDelay.Value = gif.DelayMilliseconds;
            gifReverse.Checked = gif.Reverse;
            gifDelay.Enabled = gifReverse.Enabled = gif.Enabled;
            name.Text = item?.Name ?? "";
            camera.SelectedIndex = (item?.Camera ?? -1) + 1;
            layout.SelectedIndex = (item?.Poses ?? 2) - 1;
            first.Value = item?.FirstDelay ?? 3;
            next.Value = item?.NextDelay ?? 3;
            review.Value = item?.ReviewDelay ?? 0;
            sessions.Items.Clear();
            if (item is not null)
                sessions.Items.AddRange(store.ReadSessions(item.Id).OrderByDescending(s => s.Created).ToArray());
            sessionCount.Text = sessions.Items.Count == 0 ? "Aucune session pour cet événement" :
                sessions.Items.Count == 1 ? "1 session" : $"{sessions.Items.Count} sessions";
            dirty = false;
            UpdateHeader();
            ShowSection(section);
        }
        finally { loading = false; }
    }

    private string? Overlay => pendingOverlay ?? (item is null ? null : store.GetOverlay(item));

    private void EditZones()
    {
        using var editor = new LayoutEditorForm(PhotoLayout.ResolveZones(layout.SelectedIndex + 1, zones), Overlay);
        if (editor.ShowDialog(this) != DialogResult.OK) return;
        zones = editor.Zones.Select(PhotoZone.FromRectangle).ToArray();
        MarkDirty();
        RenderPreview();
    }

    private void EditTextLayers()
    {
        using var sample = CreateLayoutPreview(includeText: false);
        using var editor = new TextLayerForm(textLayers, sample);
        if (editor.ShowDialog(this) != DialogResult.OK) return;
        textLayers = editor.Layers;
        MarkDirty();
        RenderPreview();
    }

    private void ConfigurePrinting()
    {
        using var dialog = new PrintSettingsForm(printing, options =>
        {
            if (PhotoPrinter.PrintTest(this, options))
                status.Text = "Page de test envoyée à Windows.";
        });
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            printing = dialog.Profile;
            MarkDirty();
        }
    }

    private void ImportEvent()
    {
        using var dialog = new OpenFileDialog { Filter = "Événement WoopBooth (*.woopbooth)|*.woopbooth|Archive ZIP (*.zip)|*.zip" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        BoothEvent imported = EventPackage.Import(dialog.FileName, store);
        RefreshEvents(imported.Id);
        status.Text = "Événement importé.";
    }

    private void ConfigureResult()
    {
        using var dialog = new ResultSettingsForm(resultOptions);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        resultOptions = dialog.Options;
        MarkDirty();
    }

    private void PrintSelectedSession()
    {
        if (sessions.SelectedItem is not BoothSession selected)
            throw new InvalidOperationException("Sélectionne une session à imprimer.");
        if (PhotoPrinter.Print(this, selected.Montage, printing, prompt: true))
            status.Text = "Tirage envoyé à Windows.";
    }

    private void ExportEvent()
    {
        using var dialog = new SaveFileDialog { Filter = "Événement WoopBooth (*.woopbooth)|*.woopbooth", DefaultExt = "woopbooth", FileName = "evenement.woopbooth" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        SaveEditor();
        EventPackage.Export(dialog.FileName, item!, Overlay);
        status.Text = "Réglages et cadre exportés.";
    }

    private void ImportOverlay()
    {
        using var picker = new OpenFileDialog { Filter = "Cadre PNG (*.png)|*.png" };
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        using var file = Image.FromFile(picker.FileName);
        if (file.RawFormat.Guid != System.Drawing.Imaging.ImageFormat.Png.Guid)
            throw new InvalidOperationException("Le fichier sélectionné doit être un PNG.");
        pendingOverlay = picker.FileName;
        MarkDirty();
        RenderPreview();
    }

    private Bitmap CreateLayoutPreview(bool includeText)
    {
        var frames = Enumerable.Range(1, layout.SelectedIndex + 1).Select(i => PhotoLayout.Placeholder(i)).ToArray();
        try { return PhotoLayout.Compose(frames, Overlay, zones, includeText ? textLayers : null); }
        finally { foreach (var frame in frames) frame.Dispose(); }
    }

    private void RenderPreview()
    {
        previewTitle.Text = "Aperçu du montage";
        int frames = layout.SelectedIndex + 1;
        previewDetail.Text = $"10 × 15 cm  ·  {frames} {(frames == 1 ? "pose" : "poses")}  ·  300 ppp";
        ReplaceImage(preview, CreateLayoutPreview(includeText: true));
        caption.Text = Overlay is null ? "Aucun cadre" : "Cadre PNG chargé";
    }

    private BoothEvent ReadEditor()
    {
        string title = name.Text.Trim();
        if (title.Length == 0)
        {
            ShowSection(0);
            name.Focus();
            throw new InvalidOperationException("Indique le nom de l’événement.");
        }
        return new BoothEvent(item?.Id ?? Guid.NewGuid(), title, layout.SelectedIndex + 1,
            (int)first.Value, (int)next.Value, (int)review.Value, item?.OverlayFile, camera.SelectedIndex - 1,
            zones, printing, resultOptions, textLayers, new GifOptions(gifEnabled.Checked, (int)gifDelay.Value, gifReverse.Checked));
    }

    private void SaveEditor()
    {
        item = store.Save(ReadEditor(), pendingOverlay);
        RefreshEvents(item.Id);
        status.Text = "Événement enregistré.";
    }

    private void DuplicateEvent()
    {
        BoothEvent source = ReadEditor();
        const string suffix = " (copie)";
        string title = source.Name[..Math.Min(source.Name.Length, 100 - suffix.Length)].TrimEnd();
        var copy = source with { Id = Guid.NewGuid(), Name = title + suffix, OverlayFile = null };
        BoothEvent saved = store.Save(copy, Overlay);
        RefreshEvents(saved.Id);
        status.Text = "Événement dupliqué. Les sessions restent dans l’événement d’origine.";
    }

    private void StartBooth()
    {
        SaveEditor();
        BoothEvent selected = item!;
        using var booth = new BoothForm(store, selected);
        booth.ShowDialog(this);
        RefreshEvents(selected.Id);
    }

    private void Run(System.Action action)
    {
        try { status.Text = ""; status.ForeColor = Muted; action(); }
        catch (Exception error) { status.Text = error.Message; status.ForeColor = Color.Firebrick; }
    }

    internal static void ReplaceImage(PictureBox target, Bitmap? bitmap)
    {
        Image? previous = target.Image;
        target.Image = bitmap;
        previous?.Dispose();
    }

    internal static Label Heading(string text, int size, Color? color = null) =>
        new() { Text = text, AutoSize = true, Font = new Font("Segoe UI", size, FontStyle.Bold), ForeColor = color ?? Ink };

    private static NumericUpDown Seconds(int value, int max) => new() { Maximum = max, Value = value, Dock = DockStyle.Top };

    private Button Action(string text, System.Action action, bool primary = false)
    {
        var button = new Button { Text = text, Dock = DockStyle.Fill, AutoSize = false, Padding = new Padding(5),
            UseVisualStyleBackColor = false, FlatStyle = FlatStyle.Flat };
        button.BackColor = primary ? GuestStyle.Lime : Color.White;
        button.ForeColor = Ink;
        button.FlatAppearance.BorderColor = primary ? Accent : Edge;
        button.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(224, 255, 165) : Paper;
        button.Click += (_, _) => Run(action);
        return button;
    }

    private Button SideButton(string text, System.Action action)
    {
        var button = Action(text, action);
        button.BackColor = Sidebar;
        button.ForeColor = GuestStyle.Paper;
        button.FlatAppearance.BorderColor = Color.FromArgb(76, 96, 82);
        button.FlatAppearance.MouseOverBackColor = Accent;
        button.Margin = new Padding(0, 5, 0, 0);
        return button;
    }

    private static void ConfigureList(ListBox list, bool dark)
    {
        list.DrawMode = DrawMode.OwnerDrawFixed;
        list.ItemHeight = 38;
        list.BackColor = dark ? Sidebar : Paper;
        list.ForeColor = dark ? GuestStyle.Paper : Ink;
        list.DrawItem += (_, args) =>
        {
            if (args.Index < 0) return;
            bool selected = (args.State & DrawItemState.Selected) != 0;
            Color fill = selected ? (dark ? Accent : Color.FromArgb(221, 237, 223)) : list.BackColor;
            using var brush = new SolidBrush(fill);
            args.Graphics.FillRectangle(brush, args.Bounds);
            var rectangle = Rectangle.Inflate(args.Bounds, -9, 0);
            TextRenderer.DrawText(args.Graphics, list.Items[args.Index]?.ToString(), list.Font,
                rectangle, list.ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            args.DrawFocusRectangle();
        };
    }

    private static TableLayoutPanel Card(int rows) => new()
    {
        Dock = DockStyle.Fill, ColumnCount = 1, RowCount = rows, Padding = new Padding(12),
        Margin = new Padding(4), BackColor = Color.White
    };

    private static Label DetailLabel() => new()
    {
        Dock = DockStyle.Fill, AutoEllipsis = true, ForeColor = Muted, TextAlign = ContentAlignment.MiddleLeft
    };

    private static TableLayoutPanel SettingsPage()
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, AutoScroll = true,
            Margin = new Padding(0, 0, 12, 0), Padding = new Padding(15, 13, 15, 15), BackColor = Color.White };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        return panel;
    }

    private static void AddRow(TableLayoutPanel panel, Control control, int height)
    {
        int row = panel.RowCount++;
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        panel.Controls.Add(control, 0, row);
    }

    private static void AddHeading(TableLayoutPanel panel, string title, bool small = false) =>
        AddRow(panel, new Label { Text = title, Dock = DockStyle.Fill, TextAlign = ContentAlignment.BottomLeft,
            Padding = new Padding(0, 0, 0, 9), Font = new Font("Segoe UI", small ? 11 : 15, FontStyle.Bold) }, small ? 48 : 46);

    private static void AddHint(TableLayoutPanel panel, string message) =>
        AddRow(panel, new Label { Text = message, Dock = DockStyle.Fill, ForeColor = Muted }, 65);

    private static void AddField(TableLayoutPanel panel, string title, Control field)
    {
        var fields = Columns(1);
        fields.RowCount = 2;
        fields.RowStyles.Clear();
        fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 25));
        fields.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        AddCompactField(fields, 0, title, field);
        AddRow(panel, fields, 65);
    }

    private static void AddCompactField(TableLayoutPanel panel, int column, string title, Control field)
    {
        panel.Controls.Add(new Label { Text = title, Dock = DockStyle.Fill, AutoEllipsis = true,
            TextAlign = ContentAlignment.BottomLeft }, column, 0);
        field.AccessibleName = title;
        panel.Controls.Add(field, column, 1);
    }

    private void AddAction(TableLayoutPanel panel, string title, System.Action action) =>
        AddRow(panel, Action(title, action), 47);

    private static TableLayoutPanel Columns(int count)
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = count, RowCount = 2, Margin = Padding.Empty };
        for (int i = 0; i < count; i++) panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / count));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 25));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        return panel;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) preview.Image?.Dispose();
        base.Dispose(disposing);
    }
}
