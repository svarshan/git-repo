package main

import (
	"context"
	"fmt"
	"path/filepath"
	"strings"
)

type batchResult[T any] struct {
	path  string
	value T
	err   error
}

func extractBatch(ctx context.Context, archives []string, parent, policy string) []batchResult[extraction] {
	targets := make(map[string]bool)
	results := make([]batchResult[extraction], 0, len(archives))
	for _, filename := range archives {
		if ctx.Err() != nil {
			break
		}
		target := archiveTarget(filename)
		if parent != "" {
			target = filepath.Join(parent, filepath.Base(target))
		}
		stem := target
		for i := 2; targets[strings.ToUpper(target)]; i++ {
			target = fmt.Sprintf("%s (%d)", stem, i)
		}
		targets[strings.ToUpper(target)] = true
		value, err := extractArchive(ctx, filename, target, policy, "")
		results = append(results, batchResult[extraction]{filename, value, err})
	}
	return results
}

func createBatch(ctx context.Context, sources []string, parent, format, level string, verify bool, report progressReport) []batchResult[createdArchive] {
	results := make([]batchResult[createdArchive], 0, len(sources))
	for i, filename := range sources {
		if ctx.Err() != nil {
			break
		}
		output := filepath.Join(parent, filepath.Base(filename)+"."+format)
		value, err := createArchive(ctx, []string{filename}, output, format, level, verify, func(percent int, stage string) {
			report.send((i*100+percent)/len(sources), fmt.Sprintf("%s · Архив %d из %d", stage, i+1, len(sources)))
		})
		results = append(results, batchResult[createdArchive]{filename, value, err})
	}
	return results
}
