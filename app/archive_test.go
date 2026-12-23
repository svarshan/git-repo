package main

import (
	"archive/zip"
	"context"
	"errors"
	"fmt"
	"os"
	"path/filepath"
	"strings"
	"testing"
	"time"
)

func writeZip(t *testing.T, filename, name, contents string) {
	t.Helper()
	output, err := os.Create(filename)
	if err != nil {
		t.Fatal(err)
	}
	writer := zip.NewWriter(output)
	item, err := writer.Create(name)
	if err != nil {
		t.Fatal(err)
	}
	if _, err := item.Write([]byte(contents)); err != nil {
		t.Fatal(err)
	}
	if err := writer.Close(); err != nil {
		t.Fatal(err)
	}
	if err := output.Close(); err != nil {
		t.Fatal(err)
	}
}

func mustRead(t *testing.T, filename, expected string) {
	t.Helper()
	data, err := os.ReadFile(filename)
	if err != nil || string(data) != expected {
		t.Fatalf("%s: got %q, err=%v; want %q", filename, data, err, expected)
	}
}

func TestExtractionPolicies(t *testing.T) {
	dir := t.TempDir()
	archive := filepath.Join(dir, "обед.zip")
	output := filepath.Join(dir, "результат")
	name := "Меню/Горячее.txt"
	nativeName := filepath.FromSlash(name)
	writeZip(t, archive, name, "первое и второе")
	result, err := extractArchive(context.Background(), archive, output, "keep", "")
	if err != nil || result.Written != 1 {
		t.Fatalf("first extract: %+v %v", result, err)
	}
	existing := filepath.Join(output, nativeName)
	mustRead(t, existing, "первое и второе")
	if err := os.WriteFile(existing, []byte("старая версия"), 0644); err != nil {
		t.Fatal(err)
	}
	preview, err := previewArchive(context.Background(), archive, output)
	if err != nil || preview.Conflicts != 1 {
		t.Fatalf("preview: %+v %v", preview, err)
	}
	result, err = extractArchive(context.Background(), archive, output, "keep", name)
	if err != nil || result.Renamed != 1 {
		t.Fatalf("keep extract: %+v %v", result, err)
	}
	mustRead(t, existing, "старая версия")
	mustRead(t, filepath.Join(output, filepath.FromSlash("Меню/Горячее (2).txt")), "первое и второе")
	result, err = extractArchive(context.Background(), archive, output, "skip", "")
	if err != nil || result.Skipped != 1 {
		t.Fatalf("skip extract: %+v %v", result, err)
	}
	mustRead(t, existing, "старая версия")
	result, err = extractArchive(context.Background(), archive, output, "replace", "")
	if err != nil || result.Written != 1 {
		t.Fatalf("replace extract: %+v %v", result, err)
	}
	mustRead(t, existing, "первое и второе")
}

func TestUnsafeEntryNames(t *testing.T) {
	dir := t.TempDir()
	output := filepath.Join(dir, "result")
	archive := filepath.Join(dir, "invalid.zip")
	for _, name := range []string{"../outside.txt", "folder/../../outside.txt", "C:/outside.txt", "NUL.txt", "folder/file.txt:stream", "folder/space. /file"} {
		writeZip(t, archive, name, "blocked")
		if _, err := extractArchive(context.Background(), archive, output, "keep", ""); err == nil {
			t.Errorf("accepted %q", name)
		}
	}
	if _, err := os.Stat(output); !os.IsNotExist(err) {
		t.Fatalf("unexpected output directory: %v", err)
	}
}

func TestCreateAndVerify(t *testing.T) {
	if os.Getenv("MOOLVA_TEST_ENGINE") != "1" {
		t.Skip("set MOOLVA_TEST_ENGINE=1 with the compression executable available")
	}
	dir := t.TempDir()
	folder := filepath.Join(dir, "Папка [1]")
	if err := os.Mkdir(folder, 0755); err != nil {
		t.Fatal(err)
	}
	payload := strings.Repeat("Первое, второе и компот\n", 200)
	if err := os.WriteFile(filepath.Join(folder, "Меню.txt"), []byte(payload), 0644); err != nil {
		t.Fatal(err)
	}
	other := filepath.Join(dir, "Прочее.txt")
	if err := os.WriteFile(other, []byte("Автономно"), 0644); err != nil {
		t.Fatal(err)
	}
	for _, format := range []string{"zip", "7z"} {
		archive := filepath.Join(dir, "тест."+format)
		output := filepath.Join(dir, "результат-"+format)
		created, err := createArchive(context.Background(), []string{folder, other}, archive, format, "normal", true, nil)
		if err != nil || created.Bytes <= 0 || !created.Verified {
			t.Fatalf("%s create: %+v %v", format, created, err)
		}
		if err := validateArchive(context.Background(), archive); err != nil {
			t.Fatalf("%s validate: %v", format, err)
		}
		result, err := extractArchive(context.Background(), archive, output, "keep", "")
		if err != nil || result.Written != 2 {
			t.Fatalf("%s extract: %+v %v", format, result, err)
		}
		mustRead(t, filepath.Join(output, filepath.Base(folder), "Меню.txt"), payload)
		mustRead(t, filepath.Join(output, filepath.Base(other)), "Автономно")
		if _, err := createArchive(context.Background(), []string{other}, archive, format, "normal", true, nil); err == nil {
			t.Fatal("overwrote an existing archive")
		}
	}
}

func TestExternalFixtures(t *testing.T) {
	for _, variable := range []string{"MOOLVA_RAR_TEST", "MOOLVA_TAR_TEST"} {
		filename := os.Getenv(variable)
		if filename == "" {
			continue
		}
		if err := validateArchive(context.Background(), filename); err != nil {
			t.Fatalf("%s: %v", filename, err)
		}
		result, err := extractArchive(context.Background(), filename, filepath.Join(t.TempDir(), "output"), "keep", "")
		if err != nil || result.Written < 1 {
			t.Fatalf("%s extract: %+v %v", filename, result, err)
		}
	}
}

func TestEngineProgressFrames(t *testing.T) {
	var values []int
	stream := engineProgress{last: -1, report: func(percent int) { values = append(values, percent) }}
	for _, chunk := range []string{"  0M Scan\b\b\b  ", "0%\b\b  4", "2% 2 + файл 100%.txt\r  42%\r", " 99%"} {
		stream.Write([]byte(chunk))
	}
	if fmt.Sprint(values) != "[0 42 99]" {
		t.Fatalf("progress = %v", values)
	}
}

func TestEngineIsCanceledAndWaited(t *testing.T) {
	t.Setenv("MOOLVA_ENGINE_CHILD", "1")
	ctx, cancel := context.WithTimeout(context.Background(), 8*time.Second)
	defer cancel()
	var progress bool
	err := runEngine(ctx, os.Args[0], func(percent int) {
		progress = percent == 31
		cancel()
	}, "-test.run=^TestEngineChildProcess$")
	if !progress || !errors.Is(err, context.Canceled) {
		t.Fatalf("progress=%t, cancellation=%v", progress, err)
	}
}

func TestEngineChildProcess(t *testing.T) {
	if os.Getenv("MOOLVA_ENGINE_CHILD") != "1" {
		return
	}
	fmt.Print(" 31%")
	time.Sleep(30 * time.Second)
}

func TestCanceledCreationLeavesNoPartialArchive(t *testing.T) {
	if os.Getenv("MOOLVA_TEST_ENGINE") != "1" {
		t.Skip("compression executable not available")
	}
	folder := t.TempDir()
	input := filepath.Join(folder, "input.txt")
	if err := os.WriteFile(input, []byte(strings.Repeat("data", 1024)), 0644); err != nil {
		t.Fatal(err)
	}
	target := filepath.Join(folder, "result.zip")
	ctx, cancel := context.WithCancel(context.Background())
	defer cancel()
	var percent int
	_, err := createArchive(ctx, []string{input}, target, "zip", "normal", true, func(value int, stage string) {
		percent = value
		if stage == "Проверка" {
			cancel()
		}
	})
	if !errors.Is(err, context.Canceled) || percent != 90 {
		t.Fatalf("expected to cancel at verification, progress=%d, error=%v", percent, err)
	}
	files, err := os.ReadDir(folder)
	if err != nil || len(files) != 1 || files[0].Name() != filepath.Base(input) {
		t.Fatalf("an incomplete archive or temporary directory remains: %v, %v", files, err)
	}
}
