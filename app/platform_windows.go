package main

import (
	_ "embed"
	"fmt"
	"os"
	"os/exec"
	"path/filepath"
	"runtime"
	"strings"
	"syscall"
	"unsafe"
)

//go:embed engine/7za.exe
var bundledEngine []byte

var (
	user32            = syscall.NewLazyDLL("user32.dll")
	shell32           = syscall.NewLazyDLL("shell32.dll")
	dialogDLL         = syscall.NewLazyDLL("comdlg32.dll")
	ole32             = syscall.NewLazyDLL("ole32.dll")
	shellExecute      = shell32.NewProc("ShellExecuteW")
	getOpenFileName   = dialogDLL.NewProc("GetOpenFileNameW")
	getSaveFileName   = dialogDLL.NewProc("GetSaveFileNameW")
	commonDialogError = dialogDLL.NewProc("CommDlgExtendedError")
)

func winString(value string) *uint16 {
	ptr, _ := syscall.UTF16PtrFromString(value)
	return ptr
}

func openFolder(value string) error {
	info, err := os.Stat(value)
	if err != nil {
		return err
	}
	if !info.IsDir() {
		return fmt.Errorf("папка отсутствует: %s", value)
	}
	ret, _, _ := shellExecute.Call(0, uintptr(unsafe.Pointer(winString("open"))), uintptr(unsafe.Pointer(winString(value))), 0, 0, 1)
	if ret <= 32 {
		return fmt.Errorf("Windows не удалось открыть %s (код %d)", value, ret)
	}
	return nil
}

func message(value string) {
	user32.NewProc("MessageBoxW").Call(0, uintptr(unsafe.Pointer(winString(value))), uintptr(unsafe.Pointer(winString("MoOLVa Архиватор"))), 0x10)
}

type fileDialog struct {
	Size             uint32
	Owner            uintptr
	Instance         uintptr
	Filter           *uint16
	CustomFilter     *uint16
	MaxCustomFilter  uint32
	FilterIndex      uint32
	File             *uint16
	MaxFile          uint32
	FileTitle        *uint16
	MaxFileTitle     uint32
	InitialDir       *uint16
	Title            *uint16
	Flags            uint32
	FileOffset       uint16
	FileExtension    uint16
	DefaultExtension *uint16
	CustomData       uintptr
	Hook             uintptr
	TemplateName     *uint16
	Reserved         uintptr
	ReservedFlags    uint32
	FlagsEx          uint32
}

func chooseFiles(hwnd uintptr, kind, suggested, format string) ([]string, error) {
	if kind == "folder" || kind == "destination" {
		return browseFolder(hwnd, kind)
	}
	buf := make([]uint16, 32768)
	filter := "Все файлы\x00*.*\x00\x00"
	title := "Добавить файлы"
	if kind == "archive" {
		filter = "Архивы\x00*.zip;*.7z;*.rar;*.tar;*.tar.gz;*.tgz\x00Все файлы\x00*.*\x00\x00"
		title = "Выбрать архивы"
	}
	proc := getOpenFileName
	flags := uint32(0x00080000 | 0x00001000 | 0x00000800 | 0x00000200 | 0x00000008 | 0x00000004)
	ext := ""
	if kind == "save" {
		title = "Сохранить архив"
		proc = getSaveFileName
		flags = 0x00080000 | 0x00000800 | 0x00000008 | 0x00000004
		if format != "zip" && format != "7z" {
			return nil, fmt.Errorf("выберите ZIP или 7z")
		}
		ext = format
		filter = strings.ToUpper(format) + " (*." + format + ")\x00*." + format + "\x00\x00"
		encoded, err := syscall.UTF16FromString(suggested)
		if err == nil {
			copy(buf, encoded)
		}
	}
	filterData := make([]uint16, 0, len(filter))
	for _, field := range strings.Split(filter, "\x00") {
		encoded, _ := syscall.UTF16FromString(field)
		filterData = append(filterData, encoded...)
	}
	dialog := fileDialog{
		Size: uint32(unsafe.Sizeof(fileDialog{})), Owner: hwnd, Filter: &filterData[0], FilterIndex: 1,
		File: &buf[0], MaxFile: uint32(len(buf)), Title: winString(title), Flags: flags,
	}
	if ext != "" {
		dialog.DefaultExtension = winString(ext)
	}
	ok, _, _ := proc.Call(uintptr(unsafe.Pointer(&dialog)))
	runtime.KeepAlive(dialog)
	if ok == 0 {
		code, _, _ := commonDialogError.Call()
		if code != 0 {
			return nil, fmt.Errorf("ошибка окна выбора Windows (код %d)", code)
		}
		return []string{}, nil
	}
	var paths []string
	start := 0
	for i, unit := range buf {
		if unit != 0 {
			continue
		}
		if i == start {
			break
		}
		paths = append(paths, syscall.UTF16ToString(buf[start:i]))
		start = i + 1
	}
	if len(paths) > 1 {
		parent := paths[0]
		paths = paths[1:]
		for i := range paths {
			paths[i] = filepath.Join(parent, paths[i])
		}
	}
	return paths, nil
}

type browseInfo struct {
	Owner       uintptr
	Root        uintptr
	DisplayName *uint16
	Title       *uint16
	Flags       uint32
	Callback    uintptr
	Param       uintptr
	Image       int32
}

func browseFolder(hwnd uintptr, kind string) ([]string, error) {
	runtime.LockOSThread()
	defer runtime.UnlockOSThread()
	result, _, _ := ole32.NewProc("CoInitializeEx").Call(0, 2)
	if int32(result) >= 0 {
		defer ole32.NewProc("CoUninitialize").Call()
	}
	buf := make([]uint16, 32768)
	title := "Выберите папку для добавления в архив"
	if kind == "destination" {
		title = "Выберите родительскую папку для распаковки"
	}
	dialog := browseInfo{Owner: hwnd, DisplayName: &buf[0], Title: winString(title), Flags: 0x0051}
	pidl, _, _ := shell32.NewProc("SHBrowseForFolderW").Call(uintptr(unsafe.Pointer(&dialog)))
	runtime.KeepAlive(dialog)
	if pidl == 0 {
		return []string{}, nil
	}
	defer ole32.NewProc("CoTaskMemFree").Call(pidl)
	ok, _, _ := shell32.NewProc("SHGetPathFromIDListW").Call(pidl, uintptr(unsafe.Pointer(&buf[0])))
	if ok == 0 {
		return nil, fmt.Errorf("Windows не удалось получить путь к папке")
	}
	return []string{syscall.UTF16ToString(buf)}, nil
}

func archiveEngine(dir string) (string, error) {
	name := filepath.Join(dir, "7za.exe")
	return name, os.WriteFile(name, bundledEngine, 0700)
}

func hiddenCommand(cmd *exec.Cmd) {
	cmd.SysProcAttr = &syscall.SysProcAttr{HideWindow: true, CreationFlags: 0x08000000}
}

func publishFile(source, target string) error {
	return syscall.MoveFile(winString(source), winString(target))
}
