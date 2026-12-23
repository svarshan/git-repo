package main

import (
	"fmt"
	"path/filepath"
	"strings"
)

type batchResult[T any] struct {
	path  string
	value T
	err   error
}

func extractBatch(archives []string, parent, policy string) []batchResult[extraction] {
	targets := make(map[string]bool)
	results := make([]batchResult[extraction], 0, len(archives))
	for _, filename := range archives {
		target := archiveTarget(filename)
		if parent != "" {
			target = filepath.Join(parent, filepath.Base(target))
		}
		stem := target
		for i := 2; targets[strings.ToUpper(target)]; i++ {
			target = fmt.Sprintf("%s (%d)", stem, i)
		}
		targets[strings.ToUpper(target)] = true
		value, err := extractArchive(filename, target, policy, "")
		results = append(results, batchResult[extraction]{filename, value, err})
	}
	return results
}

func createBatch(sources []string, parent, format, level string, verify bool) []batchResult[createdArchive] {
	results := make([]batchResult[createdArchive], 0, len(sources))
	for _, filename := range sources {
		output := filepath.Join(parent, filepath.Base(filename)+"."+format)
		value, err := createArchive([]string{filename}, output, format, level, verify)
		results = append(results, batchResult[createdArchive]{filename, value, err})
	}
	return results
}
