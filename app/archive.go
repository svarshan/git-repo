package main

import (
	"archive/tar"
	"archive/zip"
	"compress/gzip"
	"context"
	"errors"
	"fmt"
	"hash/crc32"
	"io"
	"io/fs"
	"os"
	"path"
	"path/filepath"
	"regexp"
	"strings"

	"github.com/bodgit/sevenzip"
	"github.com/nwaples/rardecode/v2"
)

const maxEntries = 100000

type entry struct {
	Name string `json:"name"`
	Size int64  `json:"size"`
	Dir  bool   `json:"dir"`
	crc  uint32
}

type archiveInfo struct {
	Path      string  `json:"path"`
	Target    string  `json:"target"`
	Entries   []entry `json:"entries"`
	Count     int     `json:"count"`
	Bytes     int64   `json:"bytes"`
	Conflicts int     `json:"conflicts"`
}

type visitEntry func(entry, func() (io.ReadCloser, error)) error

func archiveFormat(filename string) string {
	name := strings.ToLower(filename)
	if strings.HasSuffix(name, ".tar.gz") || strings.HasSuffix(name, ".tgz") {
		return "tar.gz"
	}
	return strings.TrimPrefix(filepath.Ext(name), ".")
}

func isArchive(filename string) bool {
	switch archiveFormat(filename) {
	case "zip", "7z", "rar", "tar.gz", "tar":
		return true
	}
	return false
}

func archiveTarget(filename string) string {
	if strings.HasSuffix(strings.ToLower(filename), ".tar.gz") {
		return filename[:len(filename)-7]
	}
	return strings.TrimSuffix(filename, filepath.Ext(filename))
}

type cancelReader struct {
	ctx context.Context
	io.Reader
}

func (r cancelReader) Read(data []byte) (int, error) {
	if err := r.ctx.Err(); err != nil {
		return 0, err
	}
	return r.Reader.Read(data)
}

type cancelFile struct {
	ctx context.Context
	*os.File
}

func (f cancelFile) Read(data []byte) (int, error) {
	return cancelReader{f.ctx, f.File}.Read(data)
}

func (f cancelFile) ReadAt(data []byte, offset int64) (int, error) {
	if err := f.ctx.Err(); err != nil {
		return 0, err
	}
	return f.File.ReadAt(data, offset)
}

type cancelFS struct{ ctx context.Context }

func (system cancelFS) Open(name string) (fs.File, error) {
	if err := system.ctx.Err(); err != nil {
		return nil, err
	}
	file, err := os.Open(name)
	if err != nil {
		return nil, err
	}
	return cancelFile{system.ctx, file}, nil
}

func walkArchive(ctx context.Context, filename string, process visitEntry) error {
	if err := ctx.Err(); err != nil {
		return err
	}
	visit := func(item entry, open func() (io.ReadCloser, error)) error {
		if err := ctx.Err(); err != nil {
			return err
		}
		return process(item, open)
	}
	var indexed cancelFile
	var size int64
	if format := archiveFormat(filename); format == "zip" || format == "7z" {
		file, err := os.Open(filename)
		if err != nil {
			return err
		}
		defer file.Close()
		info, err := file.Stat()
		if err != nil {
			return err
		}
		indexed, size = cancelFile{ctx, file}, info.Size()
	}
	switch archiveFormat(filename) {
	case "zip":
		reader, err := zip.NewReader(indexed, size)
		if err != nil {
			return err
		}
		for _, file := range reader.File {
			mode := file.Mode()
			if !mode.IsRegular() && !mode.IsDir() {
				return fmt.Errorf("особый тип записи: %q", file.Name)
			}
			if file.Flags&1 != 0 {
				return fmt.Errorf("ZIP с паролем пока не поддерживается")
			}
			if err := visit(entry{file.Name, int64(file.UncompressedSize64), mode.IsDir(), 0}, file.Open); err != nil {
				return err
			}
		}
	case "7z":
		reader, err := sevenzip.NewReader(indexed, size)
		if err != nil {
			return err
		}
		for _, file := range reader.File {
			mode := file.Mode()
			if (!mode.IsRegular() && !mode.IsDir()) || file.Attributes&0x400 != 0 {
				return fmt.Errorf("особый тип записи: %q", file.Name)
			}
			if err := visit(entry{file.Name, int64(file.UncompressedSize), mode.IsDir(), file.CRC32}, file.Open); err != nil {
				return err
			}
		}
	case "rar":
		reader, err := rardecode.OpenReader(filename, rardecode.FileSystem(cancelFS{ctx}))
		if err != nil {
			return err
		}
		defer reader.Close()
		for {
			header, err := reader.Next()
			if err == io.EOF {
				break
			}
			if err != nil {
				return err
			}
			if header.Encrypted {
				return fmt.Errorf("RAR с паролем пока не поддерживается")
			}
			if header.LinkType != 0 || (!header.Mode().IsRegular() && !header.IsDir) || header.UnKnownSize {
				return fmt.Errorf("особый тип записи: %q", header.Name)
			}
			open := func() (io.ReadCloser, error) { return io.NopCloser(reader), nil }
			if err := visit(entry{header.Name, header.UnPackedSize, header.IsDir, 0}, open); err != nil {
				return err
			}
		}
	case "tar", "tar.gz":
		file, err := os.Open(filename)
		if err != nil {
			return err
		}
		defer file.Close()
		var stream io.Reader = cancelReader{ctx, file}
		if archiveFormat(filename) == "tar.gz" {
			gzipReader, err := gzip.NewReader(stream)
			if err != nil {
				return err
			}
			defer gzipReader.Close()
			stream = gzipReader
		}
		reader := tar.NewReader(stream)
		for {
			header, err := reader.Next()
			if err == io.EOF {
				_, err = io.Copy(io.Discard, cancelReader{ctx, stream})
				return err
			}
			if err != nil {
				return err
			}
			isDir := header.Typeflag == tar.TypeDir
			if header.Typeflag != tar.TypeReg && !isDir {
				return fmt.Errorf("особый тип записи: %q", header.Name)
			}
			if isDir && (header.Name == "./" || header.Name == ".") {
				continue
			}
			open := func() (io.ReadCloser, error) { return io.NopCloser(reader), nil }
			if err := visit(entry{header.Name, header.Size, isDir, 0}, open); err != nil {
				return err
			}
		}
	default:
		return fmt.Errorf("поддерживаются ZIP, 7z, RAR, TAR и TAR.GZ")
	}
	return nil
}

var reservedDevice = regexp.MustCompile(`(?i)^(CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|COM[0-9¹²³]|LPT[0-9¹²³])$`)

func safeName(raw string, directory bool) (string, error) {
	name := strings.ReplaceAll(raw, "\\", "/")
	for strings.HasPrefix(name, "./") {
		name = strings.TrimPrefix(name, "./")
	}
	if directory {
		name = strings.TrimSuffix(name, "/")
	}
	for _, segment := range strings.Split(name, "/") {
		stem, _, _ := strings.Cut(segment, ".")
		if segment == "" || segment == "." || segment == ".." ||
			strings.TrimRight(segment, " .") != segment || strings.ContainsAny(segment, "<>:\"|?*") ||
			strings.ContainsFunc(segment, func(r rune) bool { return r < 32 }) ||
			reservedDevice.MatchString(strings.TrimRight(stem, " ")) {
			return "", fmt.Errorf("недопустимый путь в архиве: %q", raw)
		}
	}
	return name, nil
}

func scanArchive(ctx context.Context, filename, target string) (archiveInfo, error) {
	if target == "" {
		target = archiveTarget(filename)
	}
	info := archiveInfo{Path: filename, Target: target, Entries: make([]entry, 0)}
	dirs := make(map[string]string)
	files := make(map[string]bool)
	explicitDirs := make(map[string]bool)
	err := walkArchive(ctx, filename, func(item entry, _ func() (io.ReadCloser, error)) error {
		name, err := safeName(item.Name, item.Dir)
		if err != nil {
			return err
		}
		if len(info.Entries) >= maxEntries || item.Size < 0 || item.Size > (1<<62)-info.Bytes {
			return fmt.Errorf("превышен допустимый размер или число записей")
		}
		item.Name = name
		key := strings.ToUpper(name)
		if files[key] || explicitDirs[key] || (!item.Dir && dirs[key] != "") {
			return fmt.Errorf("повторяющийся или конфликтующий путь: %q", name)
		}
		if item.Dir {
			explicitDirs[key] = true
		} else {
			files[key] = true
			info.Bytes += item.Size
		}
		dir := path.Dir(name)
		if item.Dir {
			dir = name
		}
		for dir != "." {
			dirKey := strings.ToUpper(dir)
			if files[dirKey] || (dirs[dirKey] != "" && dirs[dirKey] != dir) {
				return fmt.Errorf("конфликт имён папок: %q", dir)
			}
			dirs[dirKey] = dir
			dir = path.Dir(dir)
		}
		info.Entries = append(info.Entries, item)
		return nil
	})
	info.Count = len(info.Entries)
	return info, err
}

func inspectDestination(ctx context.Context, root *os.Root, dest string, entries []entry) (int, error) {
	count := 0
	checked := make(map[string]bool)
	for _, item := range entries {
		if err := ctx.Err(); err != nil {
			return 0, err
		}
		name := filepath.Join(dest, filepath.FromSlash(item.Name))
		for parent := filepath.Dir(name); parent != "." && !checked[parent]; parent = filepath.Dir(parent) {
			fileInfo, err := root.Lstat(parent)
			if err == nil && !fileInfo.IsDir() {
				return 0, fmt.Errorf("папку перекрывает файл или ссылка: %s", parent)
			}
			if err != nil && !errors.Is(err, os.ErrNotExist) {
				return 0, err
			}
			checked[parent] = true
		}
		fileInfo, err := root.Lstat(name)
		if errors.Is(err, os.ErrNotExist) {
			continue
		}
		if err != nil {
			return 0, err
		}
		if (item.Dir && !fileInfo.IsDir()) || (!item.Dir && !fileInfo.Mode().IsRegular()) {
			return 0, fmt.Errorf("конфликт с папкой, файлом или ссылкой: %s", name)
		}
		if !item.Dir {
			count++
		}
	}
	return count, nil
}

func previewArchive(ctx context.Context, filename, target string) (archiveInfo, error) {
	info, err := scanArchive(ctx, filename, target)
	if err != nil {
		return info, err
	}
	root, err := os.OpenRoot(filepath.Dir(info.Target))
	if errors.Is(err, os.ErrNotExist) {
		return info, nil
	}
	if err != nil {
		return info, err
	}
	defer root.Close()
	info.Conflicts, err = inspectDestination(ctx, root, filepath.Base(info.Target), info.Entries)
	return info, err
}

func writeEntry(ctx context.Context, target *os.Root, name string, item entry, open func() (io.ReadCloser, error)) error {
	if item.Dir {
		return target.MkdirAll(name, 0755)
	}
	if err := target.MkdirAll(filepath.Dir(name), 0755); err != nil {
		return err
	}
	reader, err := open()
	if err != nil {
		return err
	}
	defer reader.Close()
	out, err := target.OpenFile(name, os.O_CREATE|os.O_EXCL|os.O_WRONLY, 0644)
	if err != nil {
		return err
	}
	copyErr := copyArchiveData(ctx, out, reader, item)
	closeErr := out.Close()
	if err := errors.Join(copyErr, closeErr); err != nil {
		return err
	}
	return nil
}

type extraction struct {
	Target  string `json:"target"`
	Written int    `json:"written"`
	Skipped int    `json:"skipped"`
	Renamed int    `json:"renamed"`
}

func extractArchive(ctx context.Context, filename, target, policy, selected string) (extraction, error) {
	info, err := scanArchive(ctx, filename, target)
	result := extraction{Target: info.Target}
	if err != nil {
		return result, err
	}
	if policy != "keep" && policy != "skip" && policy != "replace" {
		return result, fmt.Errorf("неизвестное действие при совпадении имён")
	}
	entries := info.Entries
	if selected != "" {
		entries = nil
		for _, item := range info.Entries {
			if item.Name == selected && !item.Dir {
				entries = []entry{item}
				break
			}
		}
		if len(entries) == 0 {
			return result, fmt.Errorf("выбранный файл отсутствует в архиве")
		}
	}
	parent, dest := filepath.Dir(info.Target), filepath.Base(info.Target)
	if _, err := safeName(dest, true); err != nil || parent == info.Target {
		return result, fmt.Errorf("укажите папку назначения внутри диска")
	}
	root, err := os.OpenRoot(parent)
	if err != nil {
		return result, err
	}
	defer root.Close()
	if _, err := inspectDestination(ctx, root, dest, entries); err != nil {
		return result, err
	}
	workingDir, err := os.MkdirTemp(parent, ".moolva-")
	if err != nil {
		return result, err
	}
	stage := filepath.Base(workingDir)
	defer root.RemoveAll(stage)
	if err := root.Mkdir(filepath.Join(stage, "data"), 0755); err != nil {
		return result, err
	}
	staging := filepath.Join(stage, "data")
	index := 0
	err = walkArchive(ctx, filename, func(item entry, open func() (io.ReadCloser, error)) error {
		name, err := safeName(item.Name, item.Dir)
		if err != nil {
			return err
		}
		item.Name = name
		if index >= len(info.Entries) || item != info.Entries[index] {
			return fmt.Errorf("содержимое архива изменилось после проверки")
		}
		index++
		if selected != "" && item.Name != selected {
			return nil
		}
		if err := writeEntry(ctx, root, filepath.Join(staging, filepath.FromSlash(item.Name)), item, open); err != nil {
			return fmt.Errorf("%s: %w", item.Name, err)
		}
		return nil
	})
	if err != nil {
		return result, err
	}
	if index != len(info.Entries) {
		return result, fmt.Errorf("содержимое архива изменилось после проверки")
	}
	if err := ctx.Err(); err != nil {
		return result, err
	}
	if _, err := root.Lstat(dest); errors.Is(err, os.ErrNotExist) {
		if err := root.Rename(staging, dest); err == nil {
			for _, item := range entries {
				if !item.Dir {
					result.Written++
				}
			}
			return result, nil
		}
	}
	if _, err := inspectDestination(ctx, root, dest, entries); err != nil {
		return result, err
	}
	if err := root.MkdirAll(dest, 0755); err != nil {
		return result, err
	}
	for _, item := range entries {
		if err := ctx.Err(); err != nil {
			return result, err
		}
		name := filepath.FromSlash(item.Name)
		if item.Dir {
			if err := root.MkdirAll(filepath.Join(dest, name), 0755); err != nil {
				return result, err
			}
			continue
		}
		if err := mergeFile(ctx, root, filepath.Join(staging, name), filepath.Join(dest, name), policy, &result); err != nil {
			return result, fmt.Errorf("%s: %w", item.Name, err)
		}
	}
	return result, nil
}

func mergeFile(ctx context.Context, root *os.Root, source, target, policy string, result *extraction) error {
	if err := root.MkdirAll(filepath.Dir(target), 0755); err != nil {
		return err
	}
	if policy == "replace" {
		if err := root.Rename(source, target); err != nil {
			return err
		}
		result.Written++
		return nil
	}
	candidate := target
	extension := filepath.Ext(target)
	stem := strings.TrimSuffix(target, extension)
	for n := 1; n <= 10000; n++ {
		if err := ctx.Err(); err != nil {
			return err
		}
		err := copyNewFile(ctx, root, source, candidate)
		if err == nil {
			result.Written++
			if candidate != target {
				result.Renamed++
			}
			return nil
		}
		if !errors.Is(err, fs.ErrExist) {
			return err
		}
		if policy == "skip" {
			result.Skipped++
			return nil
		}
		candidate = fmt.Sprintf("%s (%d)%s", stem, n+1, extension)
	}
	return fmt.Errorf("исчерпаны свободные имена")
}

func copyNewFile(ctx context.Context, root *os.Root, source, target string) error {
	in, err := root.Open(source)
	if err != nil {
		return err
	}
	defer in.Close()
	out, err := root.OpenFile(target, os.O_WRONLY|os.O_CREATE|os.O_EXCL, 0644)
	if err != nil {
		return err
	}
	_, copyErr := io.Copy(out, cancelReader{ctx, in})
	if err := errors.Join(copyErr, out.Close()); err != nil {
		root.Remove(target)
		return err
	}
	return nil
}

func validateEntry(ctx context.Context, item entry, open func() (io.ReadCloser, error)) error {
	reader, err := open()
	if err != nil {
		return err
	}
	defer reader.Close()
	return copyArchiveData(ctx, io.Discard, reader, item)
}

func copyArchiveData(ctx context.Context, out io.Writer, reader io.Reader, item entry) error {
	sum := crc32.NewIEEE()
	if item.crc != 0 {
		out = io.MultiWriter(out, sum)
	}
	n, err := io.Copy(out, io.LimitReader(cancelReader{ctx, reader}, item.Size+1))
	if err != nil {
		return err
	}
	if n != item.Size {
		return fmt.Errorf("размер файла отличается от указанного в архиве")
	}
	if item.crc != 0 && sum.Sum32() != item.crc {
		return fmt.Errorf("контрольная сумма файла не совпадает")
	}
	return nil
}
