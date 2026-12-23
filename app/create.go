package main

import (
	"bytes"
	"context"
	"fmt"
	"io"
	"io/fs"
	"os"
	"os/exec"
	"path/filepath"
	"strconv"
	"strings"
)

type createdArchive struct {
	Path       string `json:"path"`
	Bytes      int64  `json:"bytes"`
	InputBytes int64  `json:"inputBytes"`
	Verified   bool   `json:"verified"`
}

func confirmSources(ctx context.Context, sources []string, output string) (int64, error) {
	if len(sources) == 0 {
		return 0, fmt.Errorf("добавьте файлы или папки")
	}
	var total int64
	seen := make(map[string]bool)
	for _, source := range sources {
		if !filepath.IsAbs(source) {
			return 0, fmt.Errorf("источник должен быть абсолютным путём")
		}
		name := strings.ToUpper(filepath.Base(source))
		if seen[name] {
			return 0, fmt.Errorf("для одного архива имена верхнего уровня должны различаться: %s", filepath.Base(source))
		}
		seen[name] = true
		if rel, err := filepath.Rel(source, output); err == nil && rel != ".." && !strings.HasPrefix(rel, ".."+string(filepath.Separator)) {
			return 0, fmt.Errorf("выберите путь архива за пределами исходной папки")
		}
		if err := filepath.WalkDir(source, func(fullPath string, item fs.DirEntry, err error) error {
			if ctx.Err() != nil {
				return ctx.Err()
			}
			if err != nil {
				return err
			}
			info, err := item.Info()
			if err != nil {
				return err
			}
			if !info.IsDir() && !info.Mode().IsRegular() {
				return fmt.Errorf("ссылки и специальные файлы не архивируются: %s", fullPath)
			}
			if _, err := safeName(item.Name(), item.IsDir()); err != nil {
				return err
			}
			if !info.IsDir() {
				total += info.Size()
			}
			return nil
		}); err != nil {
			return 0, err
		}
	}
	return total, nil
}

func createArchive(ctx context.Context, sources []string, output, format, level string, verify bool, report progressReport) (createdArchive, error) {
	result := createdArchive{Path: output}
	if err := ctx.Err(); err != nil {
		return result, err
	}
	report.send(0, "Подготовка")
	if format != "zip" && format != "7z" {
		return result, fmt.Errorf("выберите ZIP или 7z")
	}
	if !filepath.IsAbs(output) || filepath.Ext(strings.ToLower(output)) != "."+format {
		return result, fmt.Errorf("выберите путь с расширением .%s", format)
	}
	compression := map[string]string{"fast": "-mx=1", "normal": "-mx=5", "maximum": "-mx=9"}
	method, ok := compression[level]
	if !ok {
		return result, fmt.Errorf("неизвестный уровень сжатия")
	}
	if _, err := os.Lstat(output); err == nil {
		return result, fmt.Errorf("архив с таким именем уже существует: %s", output)
	} else if !os.IsNotExist(err) {
		return result, err
	}
	inputBytes, err := confirmSources(ctx, sources, output)
	if err != nil {
		return result, err
	}
	result.InputBytes = inputBytes
	parent := filepath.Dir(output)
	dir, err := os.MkdirTemp(parent, ".moolva-create-")
	if err != nil {
		return result, err
	}
	defer os.RemoveAll(dir)
	engine, err := archiveEngine(dir)
	if err != nil {
		return result, err
	}
	temporary := filepath.Join(dir, "archive."+format)
	list := filepath.Join(dir, "inputs.txt")
	if err := os.WriteFile(list, []byte(strings.Join(sources, "\n")+"\n"), 0600); err != nil {
		return result, err
	}
	args := []string{"a", "-t" + format, method, "-scsUTF-8", "-sccUTF-8", "-spd", "-bso0", "-bsp1", "-bse2", temporary, "@" + list}
	end := 99
	if verify {
		end = 90
	}
	report.send(0, "Сжатие")
	if err := runEngine(ctx, engine, func(p int) { report.send(p*end/100, "Сжатие") }, args...); err != nil {
		return result, err
	}
	if verify {
		report.send(90, "Проверка")
		if err := runEngine(ctx, engine, func(p int) { report.send(90+p*9/100, "Проверка") }, "t", "-sccUTF-8", "-bso0", "-bsp1", "-bse2", "--", temporary); err != nil {
			return result, fmt.Errorf("проверка архива: %w", err)
		}
	}
	report.send(99, "Сохранение")
	if err := ctx.Err(); err != nil {
		return result, err
	}
	info, err := os.Stat(temporary)
	if err != nil {
		return result, err
	}
	result.Bytes = info.Size()
	if err := publishFile(temporary, output); err != nil {
		return result, err
	}
	result.Verified = verify
	report.send(100, "Готово")
	return result, nil
}

func validateArchive(ctx context.Context, filename string) error {
	if _, err := scanArchive(ctx, filename, ""); err != nil {
		return err
	}
	return walkArchive(ctx, filename, func(item entry, open func() (io.ReadCloser, error)) error {
		if item.Dir {
			return nil
		}
		if err := validateEntry(ctx, item, open); err != nil {
			return fmt.Errorf("%s: %w", item.Name, err)
		}
		return nil
	})
}

type progressReport func(int, string)

func (report progressReport) send(percent int, stage string) {
	if report != nil {
		report(percent, stage)
	}
}

// 7-Zip prints percentages with backspaces or carriage returns, depending on the console.
type engineProgress struct {
	report   func(int)
	prefix   []byte
	last     int
	overflow bool
}

func (stream *engineProgress) Write(data []byte) (int, error) {
	for _, char := range data {
		switch char {
		case '\b', '\r', '\n':
			stream.prefix = stream.prefix[:0]
			stream.overflow = false
		case '%':
			value, err := strconv.Atoi(strings.TrimSpace(string(stream.prefix)))
			if !stream.overflow && err == nil && value >= 0 && value <= 100 && value > stream.last {
				stream.last = value
				stream.report(value)
			}
			stream.overflow = true
		default:
			if len(stream.prefix) < 12 {
				stream.prefix = append(stream.prefix, char)
			} else {
				stream.overflow = true
			}
		}
	}
	return len(data), nil
}

func runEngine(ctx context.Context, engine string, report func(int), args ...string) error {
	cmd := exec.CommandContext(ctx, engine, args...)
	hiddenCommand(cmd)
	if report != nil {
		cmd.Stdout = &engineProgress{report: report, last: -1}
	}
	var output bytes.Buffer
	cmd.Stderr = &output
	err := cmd.Run()
	if ctx.Err() != nil {
		return ctx.Err()
	}
	if err != nil {
		message := strings.TrimSpace(output.String())
		if len(message) > 1000 {
			message = message[:1000]
		}
		if message == "" {
			message = err.Error()
		}
		return fmt.Errorf("движок сжатия: %s", message)
	}
	return nil
}
