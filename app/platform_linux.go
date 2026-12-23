package main

import (
	"os"
	"os/exec"
)

func archiveEngine(_ string) (string, error) {
	return exec.LookPath("7zz")
}

func hiddenCommand(_ *exec.Cmd) {}

func publishFile(source, target string) error {
	return os.Link(source, target)
}
