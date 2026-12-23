package main

import (
	"fmt"
	"io"
	"io/fs"
	"os"
	"os/exec"
	"path/filepath"
	"strings"
)

type createdArchive struct {
	Path       string `json:"path"`
	Bytes      int64  `json:"bytes"`
	InputBytes int64  `json:"inputBytes"`
	Verified   bool   `json:"verified"`
}

func confirmSources(sources []string, output string) (int64, error) {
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

func createArchive(sources []string, output, format, level string, verify bool) (createdArchive, error) {
	result := createdArchive{Path: output, Verified: verify}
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
	inputBytes, err := confirmSources(sources, output)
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
	args := []string{"a", "-t" + format, method, "-scsUTF-8", "-sccUTF-8", "-spd", "-bso0", "-bsp0", "-bse2", temporary, "@" + list}
	if err := runEngine(engine, args...); err != nil {
		return result, err
	}
	if verify {
		if err := runEngine(engine, "t", "-sccUTF-8", "-bso0", "-bsp0", "-bse2", "--", temporary); err != nil {
			return result, fmt.Errorf("проверка архива: %w", err)
		}
	}
	info, err := os.Stat(temporary)
	if err != nil {
		return result, err
	}
	result.Bytes = info.Size()
	if err := publishFile(temporary, output); err != nil {
		return result, err
	}
	return result, nil
}

func validateArchive(filename string) error {
	if _, err := scanArchive(filename, ""); err != nil {
		return err
	}
	return walkArchive(filename, func(item entry, open func() (io.ReadCloser, error)) error {
		if item.Dir {
			return nil
		}
		if err := validateEntry(item, open); err != nil {
			return fmt.Errorf("%s: %w", item.Name, err)
		}
		return nil
	})
}

func runEngine(engine string, args ...string) error {
	cmd := exec.Command(engine, args...)
	hiddenCommand(cmd)
	output, err := cmd.CombinedOutput()
	if err != nil {
		message := strings.TrimSpace(string(output))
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
