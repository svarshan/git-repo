package main

import (
	"context"
	"fmt"
	"os"
	"path/filepath"
	"runtime"
	"strings"

	"github.com/lxn/walk"
	d "github.com/lxn/walk/declarative"
)

const appTitle = "MoOLVa Архиватор 1.2"

var conflictChoices = []string{"Сохранить обе версии", "Пропустить", "Заменить"}

type archiveRow struct {
	Name string
	Size string
	file entry
}

type desktop struct {
	window         *walk.MainWindow
	tabs           *walk.TabWidget
	progress       *walk.ProgressBar
	status         *walk.Label
	busy           bool
	stop           context.CancelFunc
	closeAfterWork bool
	cancelButton   *walk.PushButton

	archivePath       *walk.LineEdit
	destination       *walk.LineEdit
	search            *walk.LineEdit
	archiveTable      *walk.TableView
	summary           *walk.Label
	policy            *walk.ComboBox
	verifyArchive     *walk.PushButton
	extractAll        *walk.PushButton
	extractOne        *walk.PushButton
	chooseDestination *walk.PushButton
	openExtracted     *walk.PushButton
	preview           archiveInfo
	rows              []archiveRow
	extractedFolder   string

	sourceList    *walk.ListBox
	format        *walk.ComboBox
	level         *walk.ComboBox
	verifyCreated *walk.CheckBox
	separate      *walk.CheckBox
	createButton  *walk.PushButton
	sources       []string

	batchList   *walk.ListBox
	batchFolder *walk.LineEdit
	batchPolicy *walk.ComboBox
	batchButton *walk.PushButton
	archives    []string
	batchParent string
}

func main() {
	runtime.LockOSThread()
	ui := &desktop{}
	if err := ui.createWindow(); err != nil {
		message(err.Error())
		return
	}
	ui.window.Synchronize(func() { ui.acceptPaths(os.Args[1:]) })
	ui.window.Run()
}

func (ui *desktop) createWindow() error {
	window := d.MainWindow{
		AssignTo: &ui.window, Title: appTitle, Size: d.Size{Width: 950, Height: 660},
		MinSize:     d.Size{Width: 760, Height: 530},
		Font:        d.Font{Family: "Segoe UI", PointSize: 10},
		Layout:      d.VBox{Margins: d.Margins{Left: 18, Right: 18, Top: 16, Bottom: 12}, Spacing: 10},
		OnDropFiles: ui.acceptPaths,
		Children: []d.Widget{
			d.Label{Text: "MoOLVa Архиватор", Font: d.Font{Family: "Segoe UI", PointSize: 19, Bold: true}},
			d.TabWidget{AssignTo: &ui.tabs, StretchFactor: 1, Pages: []d.TabPage{ui.openPage(), ui.createPage(), ui.batchPage()}},
			d.ProgressBar{AssignTo: &ui.progress, Visible: false},
			d.Composite{Layout: d.HBox{MarginsZero: true}, Children: []d.Widget{
				d.Label{AssignTo: &ui.status, Text: "Готово к работе", StretchFactor: 1},
				d.PushButton{AssignTo: &ui.cancelButton, Text: "Отмена", Visible: false, OnClicked: ui.cancelWork},
			}},
		},
	}
	if err := window.Create(); err != nil {
		return err
	}
	if icon, err := walk.NewIconFromResourceId(1); err == nil {
		ui.window.SetIcon(icon)
	}
	ui.window.Closing().Attach(func(canceled *bool, _ walk.CloseReason) {
		if ui.busy {
			*canceled = true
			ui.closeAfterWork = true
			ui.cancelWork()
		}
	})
	return nil
}

func (ui *desktop) openPage() d.TabPage {
	return d.TabPage{Title: "Открыть архив", Layout: d.VBox{}, Children: []d.Widget{
		d.Composite{Layout: d.HBox{MarginsZero: true}, Children: []d.Widget{
			d.PushButton{Text: "Выбрать архив…", OnClicked: ui.pickArchive},
			d.PushButton{AssignTo: &ui.verifyArchive, Text: "Проверить целостность", Enabled: false, OnClicked: ui.checkArchive},
			d.HSpacer{},
		}},
		d.Label{Text: "Архив"},
		d.LineEdit{AssignTo: &ui.archivePath, ReadOnly: true, Text: "Выберите или перетащите ZIP, 7z, RAR, TAR или TAR.GZ"},
		d.Composite{Layout: d.HBox{MarginsZero: true}, Children: []d.Widget{
			d.Label{Text: "Поиск по имени"},
			d.LineEdit{AssignTo: &ui.search, OnTextChanged: ui.updateRows, StretchFactor: 1},
		}},
		d.TableView{
			AssignTo: &ui.archiveTable, StretchFactor: 1, AlternatingRowBG: true, LastColumnStretched: true,
			Columns:               []d.TableViewColumn{{Name: "Size", DataMember: "Size", Title: "Размер", Width: 105}, {Name: "Name", DataMember: "Name", Title: "Имя и путь", Width: 570}},
			OnCurrentIndexChanged: ui.updateSelected,
		},
		d.Label{AssignTo: &ui.summary, Text: "Архив пока не выбран"},
		d.Composite{Layout: d.HBox{MarginsZero: true}, Children: []d.Widget{
			d.LineEdit{AssignTo: &ui.destination, ReadOnly: true, StretchFactor: 1},
			d.PushButton{AssignTo: &ui.chooseDestination, Text: "Папка распаковки…", Enabled: false, OnClicked: ui.chooseTarget},
		}},
		d.Composite{Layout: d.HBox{MarginsZero: true}, Children: []d.Widget{
			d.Label{Text: "При совпадении имён"},
			d.ComboBox{AssignTo: &ui.policy, Model: conflictChoices, CurrentIndex: 0},
			d.HSpacer{},
			d.PushButton{AssignTo: &ui.openExtracted, Text: "Открыть папку", Enabled: false, OnClicked: func() { ui.showFolder(ui.extractedFolder) }},
			d.PushButton{AssignTo: &ui.extractOne, Text: "Извлечь выбранный", Enabled: false, OnClicked: ui.extractSelected},
			d.PushButton{AssignTo: &ui.extractAll, Text: "Распаковать всё", Enabled: false, OnClicked: func() { ui.extract("") }},
		}},
	}}
}

func (ui *desktop) createPage() d.TabPage {
	return d.TabPage{Title: "Создать архив", Layout: d.VBox{}, Children: []d.Widget{
		d.Composite{Layout: d.HBox{MarginsZero: true}, Children: []d.Widget{
			d.PushButton{Text: "Добавить файлы…", OnClicked: func() { ui.addPicked("files") }},
			d.PushButton{Text: "Добавить папку…", OnClicked: func() { ui.addPicked("folder") }},
			d.PushButton{Text: "Убрать выбранное", OnClicked: func() {
				ui.sources = omit(ui.sources, ui.sourceList.CurrentIndex())
				ui.updateQueues()
			}},
			d.HSpacer{},
		}},
		d.ListBox{AssignTo: &ui.sourceList, StretchFactor: 1},
		d.Composite{Layout: d.HBox{MarginsZero: true}, Children: []d.Widget{
			d.Label{Text: "Формат"},
			d.ComboBox{AssignTo: &ui.format, Model: []string{"ZIP", "7z"}, CurrentIndex: 0},
			d.Label{Text: "Сжатие"},
			d.ComboBox{AssignTo: &ui.level, Model: []string{"Быстро", "Обычно", "Максимум"}, CurrentIndex: 1},
			d.HSpacer{},
		}},
		d.CheckBox{AssignTo: &ui.verifyCreated, Text: "Проверить архив после записи", Checked: true},
		d.CheckBox{AssignTo: &ui.separate, Text: "Создать отдельный архив для каждого файла или папки"},
		d.Composite{Layout: d.HBox{MarginsZero: true}, Children: []d.Widget{
			d.HSpacer{},
			d.PushButton{AssignTo: &ui.createButton, Text: "Создать…", Enabled: false, OnClicked: ui.compress},
		}},
	}}
}

func (ui *desktop) batchPage() d.TabPage {
	return d.TabPage{Title: "Пакетная распаковка", Layout: d.VBox{}, Children: []d.Widget{
		d.Composite{Layout: d.HBox{MarginsZero: true}, Children: []d.Widget{
			d.PushButton{Text: "Добавить архивы…", OnClicked: ui.addArchives},
			d.PushButton{Text: "Убрать выбранное", OnClicked: func() {
				ui.archives = omit(ui.archives, ui.batchList.CurrentIndex())
				ui.updateQueues()
			}},
			d.HSpacer{},
		}},
		d.ListBox{AssignTo: &ui.batchList, StretchFactor: 1},
		d.Composite{Layout: d.HBox{MarginsZero: true}, Children: []d.Widget{
			d.LineEdit{AssignTo: &ui.batchFolder, ReadOnly: true, Text: "Отдельные папки рядом с исходными архивами", StretchFactor: 1},
			d.PushButton{Text: "Выбрать расположение…", OnClicked: ui.chooseBatchParent},
		}},
		d.Composite{Layout: d.HBox{MarginsZero: true}, Children: []d.Widget{
			d.Label{Text: "При совпадении имён"},
			d.ComboBox{AssignTo: &ui.batchPolicy, Model: conflictChoices, CurrentIndex: 0},
			d.HSpacer{},
			d.PushButton{AssignTo: &ui.batchButton, Text: "Распаковать", Enabled: false, OnClicked: ui.extractMany},
		}},
	}}
}

func (ui *desktop) pick(kind, filename, format string) []string {
	paths, err := chooseFiles(uintptr(ui.window.Handle()), kind, filename, format)
	if err != nil {
		ui.error(err.Error())
	}
	return paths
}

func (ui *desktop) error(text string) {
	walk.MsgBox(ui.window, appTitle, text, walk.MsgBoxIconError)
}

func (ui *desktop) cancelWork() {
	if !ui.busy || ui.stop == nil {
		return
	}
	ui.stop()
	ui.cancelButton.SetEnabled(false)
	ui.status.SetText("Отменяю операцию…")
}

func (ui *desktop) start(text string, measured bool, work func(context.Context, progressReport) func()) {
	if ui.busy {
		return
	}
	ctx, stop := context.WithCancel(context.Background())
	ui.busy = true
	ui.stop = stop
	ui.tabs.SetEnabled(false)
	ui.cancelButton.SetEnabled(true)
	ui.cancelButton.SetVisible(true)
	ui.progress.SetVisible(true)
	ui.progress.SetMarqueeMode(!measured)
	if measured {
		ui.progress.SetRange(0, 100)
		ui.progress.SetValue(0)
		text += " 0%"
	}
	ui.status.SetText(text)
	go func() {
		var report progressReport
		if measured {
			lastPercent, lastStage := -1, ""
			report = func(percent int, stage string) {
				if ctx.Err() != nil || (percent == lastPercent && stage == lastStage) {
					return
				}
				lastPercent, lastStage = percent, stage
				ui.window.Synchronize(func() {
					if ctx.Err() == nil {
						ui.progress.SetValue(percent)
						ui.status.SetText(fmt.Sprintf("%s · %d%%", stage, percent))
					}
				})
			}
		}
		done := work(ctx, report)
		ui.window.Synchronize(func() {
			wasCanceled := ctx.Err() != nil
			stop()
			ui.stop = nil
			ui.busy = false
			if ui.closeAfterWork {
				ui.window.Close()
				return
			}
			ui.progress.SetMarqueeMode(false)
			ui.progress.SetVisible(false)
			ui.cancelButton.SetVisible(false)
			ui.tabs.SetEnabled(true)
			if wasCanceled {
				ui.status.SetText("Операция отменена. Уже готовые файлы сохранены.")
				return
			}
			ui.status.SetText("Готово к работе")
			done()
		})
	}()
}

func (ui *desktop) pickArchive() {
	ui.acceptPaths(ui.pick("archive", "", ""))
}

func (ui *desktop) acceptPaths(paths []string) {
	if ui.busy || len(paths) == 0 {
		return
	}
	var files []string
	allArchives := true
	for _, name := range paths {
		filename, err := filepath.Abs(name)
		if err != nil {
			continue
		}
		info, err := os.Stat(filename)
		if err == nil {
			files = append(files, filename)
			allArchives = allArchives && info.Mode().IsRegular() && isArchive(filename)
		}
	}
	if len(files) == 0 {
		return
	}
	switch {
	case allArchives && len(files) == 1:
		ui.tabs.SetCurrentIndex(0)
		ui.loadArchive(files[0], "")
	case allArchives:
		ui.tabs.SetCurrentIndex(2)
		ui.archives = appendDistinct(ui.archives, files)
		ui.updateQueues()
	default:
		ui.tabs.SetCurrentIndex(1)
		ui.sources = appendDistinct(ui.sources, files)
		ui.updateQueues()
	}
}

func (ui *desktop) loadArchive(filename, target string) {
	ui.start("Читаю содержимое архива…", false, func(ctx context.Context, _ progressReport) func() {
		info, err := previewArchive(ctx, filename, target)
		return func() {
			if err != nil {
				ui.error(err.Error())
				return
			}
			ui.preview = info
			ui.archivePath.SetText(info.Path)
			ui.destination.SetText(info.Target)
			ui.search.SetText("")
			ui.updateRows()
			ui.verifyArchive.SetEnabled(true)
			ui.chooseDestination.SetEnabled(true)
			ui.extractAll.SetEnabled(true)
			ui.extractedFolder = ""
			ui.openExtracted.SetEnabled(false)
		}
	})
}

func (ui *desktop) updateRows() {
	if ui.archiveTable == nil || ui.search == nil {
		return
	}
	query := strings.ToLower(strings.TrimSpace(ui.search.Text()))
	rows := make([]archiveRow, 0)
	total := 0
	for _, item := range ui.preview.Entries {
		if !strings.Contains(strings.ToLower(item.Name), query) {
			continue
		}
		total++
		if len(rows) >= 5000 {
			continue
		}
		size := readableSize(item.Size)
		if item.Dir {
			size = "Папка"
		}
		rows = append(rows, archiveRow{Name: item.Name, Size: size, file: item})
	}
	ui.rows = rows
	ui.archiveTable.SetModel(rows)
	ui.archiveTable.SetCurrentIndex(-1)
	if ui.preview.Path != "" {
		summary := fmt.Sprintf("Записей %d   ·   Данные %s   ·   Совпадений %d", ui.preview.Count, readableSize(ui.preview.Bytes), ui.preview.Conflicts)
		if len(rows) < total || query != "" {
			summary += fmt.Sprintf("   ·   Показано %d из %d", len(rows), total)
		}
		ui.summary.SetText(summary)
	}
	ui.updateSelected()
}

func (ui *desktop) updateSelected() {
	if ui.extractOne == nil || ui.archiveTable == nil {
		return
	}
	i := ui.archiveTable.CurrentIndex()
	ui.extractOne.SetEnabled(i >= 0 && i < len(ui.rows) && !ui.rows[i].file.Dir)
}

func (ui *desktop) chooseTarget() {
	paths := ui.pick("destination", "", "")
	if len(paths) > 0 {
		ui.loadArchive(ui.preview.Path, filepath.Join(paths[0], filepath.Base(archiveTarget(ui.preview.Path))))
	}
}

func (ui *desktop) checkArchive() {
	filename := ui.preview.Path
	ui.start("Проверяю целостность архива…", false, func(ctx context.Context, _ progressReport) func() {
		err := validateArchive(ctx, filename)
		return func() {
			if err != nil {
				ui.error(err.Error())
				return
			}
			ui.status.SetText("Проверка завершена. Ошибок чтения не обнаружено.")
		}
	})
}

func (ui *desktop) extractSelected() {
	index := ui.archiveTable.CurrentIndex()
	if index >= 0 && index < len(ui.rows) && !ui.rows[index].file.Dir {
		ui.extract(ui.rows[index].file.Name)
	}
}

func (ui *desktop) policyFor(combo *walk.ComboBox) (string, bool) {
	switch combo.CurrentIndex() {
	case 1:
		return "skip", true
	case 2:
		answer := walk.MsgBox(ui.window, appTitle, "Заменить существующие файлы с совпадающими именами?", walk.MsgBoxYesNo|walk.MsgBoxIconWarning|walk.MsgBoxDefButton2)
		return "replace", answer == walk.DlgCmdYes
	default:
		return "keep", true
	}
}

func (ui *desktop) extract(selected string) {
	policy, ok := ui.policyFor(ui.policy)
	if !ok {
		return
	}
	filename, target := ui.preview.Path, ui.preview.Target
	ui.start("Распаковываю архив…", false, func(ctx context.Context, _ progressReport) func() {
		result, err := extractArchive(ctx, filename, target, policy, selected)
		current, previewErr := previewArchive(ctx, filename, target)
		return func() {
			if previewErr == nil {
				ui.preview = current
				ui.updateRows()
			}
			if err != nil {
				ui.error(extractionReport(result, err))
				return
			}
			ui.extractedFolder = result.Target
			ui.openExtracted.SetEnabled(true)
			ui.status.SetText(extractionReport(result, nil))
		}
	})
}

func (ui *desktop) showFolder(filename string) {
	if err := openFolder(filename); err != nil {
		ui.error(err.Error())
	}
}

func (ui *desktop) addPicked(kind string) {
	ui.sources = appendDistinct(ui.sources, ui.pick(kind, "", ""))
	ui.updateQueues()
}

func (ui *desktop) addArchives() {
	for _, path := range ui.pick("archive", "", "") {
		if !isArchive(path) {
			ui.error("Неподдерживаемый формат: " + filepath.Base(path))
			continue
		}
		ui.archives = appendDistinct(ui.archives, []string{path})
	}
	ui.updateQueues()
}

func (ui *desktop) updateQueues() {
	ui.sourceList.SetModel(ui.sources)
	ui.batchList.SetModel(ui.archives)
	ui.createButton.SetEnabled(len(ui.sources) > 0)
	ui.batchButton.SetEnabled(len(ui.archives) > 0)
}

func (ui *desktop) chooseBatchParent() {
	paths := ui.pick("destination", "", "")
	if len(paths) > 0 {
		ui.batchParent = paths[0]
		ui.batchFolder.SetText(paths[0])
	}
}

func (ui *desktop) compress() {
	format := "zip"
	if ui.format.CurrentIndex() == 1 {
		format = "7z"
	}
	level := "normal"
	switch ui.level.CurrentIndex() {
	case 0:
		level = "fast"
	case 2:
		level = "maximum"
	}
	sources := append([]string(nil), ui.sources...)
	if len(sources) == 0 {
		return
	}
	separate, verify := ui.separate.Checked(), ui.verifyCreated.Checked()
	kind, name := "save", "Архив."+format
	if len(sources) == 1 {
		name = filepath.Base(sources[0]) + "." + format
	}
	if separate {
		kind = "destination"
	}
	paths := ui.pick(kind, name, format)
	if len(paths) == 0 {
		return
	}
	target := paths[0]
	ui.start("Архивация…", true, func(ctx context.Context, report progressReport) func() {
		if separate {
			results := createBatch(ctx, sources, target, format, level, verify, report)
			return func() {
				ui.showReport("Создание архивов", formatBatch(results, creationReport))
			}
		}
		result, err := createArchive(ctx, sources, target, format, level, verify, report)
		return func() {
			if err != nil {
				ui.error(err.Error())
				return
			}
			ui.status.SetText("Архив создан. " + creationReport(result, nil))
		}
	})
}

func (ui *desktop) extractMany() {
	policy, ok := ui.policyFor(ui.batchPolicy)
	if !ok {
		return
	}
	archives := append([]string(nil), ui.archives...)
	parent := ui.batchParent
	ui.start("Распаковываю архивы по очереди…", false, func(ctx context.Context, _ progressReport) func() {
		results := extractBatch(ctx, archives, parent, policy)
		return func() { ui.showReport("Пакетная распаковка", formatBatch(results, extractionReport)) }
	})
}

func (ui *desktop) showReport(title, details string) {
	_, err := (d.Dialog{Title: title, MinSize: d.Size{Width: 620, Height: 340}, Layout: d.VBox{},
		Children: []d.Widget{d.TextEdit{Text: details, ReadOnly: true, HScroll: true, VScroll: true, StretchFactor: 1}},
	}).Run(ui.window)
	if err != nil {
		ui.error(err.Error())
	}
}
