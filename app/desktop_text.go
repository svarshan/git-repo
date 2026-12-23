package main

import (
	"fmt"
	"path/filepath"
	"strings"
)

func appendDistinct(queue, paths []string) []string {
	seen := make(map[string]bool, len(queue))
	for _, filename := range queue {
		seen[strings.ToUpper(filename)] = true
	}
	for _, filename := range paths {
		key := strings.ToUpper(filename)
		if !seen[key] {
			queue = append(queue, filename)
			seen[key] = true
		}
	}
	return queue
}

func omit(paths []string, index int) []string {
	if index < 0 || index >= len(paths) {
		return paths
	}
	return append(paths[:index], paths[index+1:]...)
}

func readableSize(bytes int64) string {
	units := []string{"Б", "КБ", "МБ", "ГБ", "ТБ", "ПБ", "ЭБ"}
	value, unit := float64(bytes), 0
	for value >= 1024 && unit < len(units)-1 {
		value /= 1024
		unit++
	}
	if unit == 0 {
		return fmt.Sprintf("%d %s", bytes, units[unit])
	}
	return strings.ReplaceAll(fmt.Sprintf("%.1f %s", value, units[unit]), ".", ",")
}

func extractionReport(result extraction, err error) string {
	counts := fmt.Sprintf("Записано %d · Пропущено %d · Переименовано %d", result.Written, result.Skipped, result.Renamed)
	if err != nil {
		return err.Error() + "\r\n" + counts
	}
	return counts
}

func creationReport(result createdArchive, err error) string {
	if err != nil {
		return err.Error()
	}
	status := fmt.Sprintf("%s · %s", filepath.Base(result.Path), readableSize(result.Bytes))
	if result.Verified {
		status += " · Целостность проверена"
	}
	return status
}

func formatBatch[T any](items []batchResult[T], format func(T, error) string) string {
	lines := make([]string, 0, len(items))
	for _, item := range items {
		line := item.path + "\r\n"
		if item.err != nil {
			line += "Ошибка · "
		}
		lines = append(lines, line+format(item.value, item.err))
	}
	return strings.Join(lines, "\r\n\r\n")
}
