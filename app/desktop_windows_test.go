package main

import (
	"context"
	"runtime"
	"testing"
)

func TestCloseCancelsActiveWorkAndExits(t *testing.T) {
	runtime.LockOSThread()
	defer runtime.UnlockOSThread()
	ui := &desktop{}
	if err := ui.createWindow(); err != nil {
		t.Fatal(err)
	}
	cleaned := make(chan struct{})
	ui.window.Synchronize(func() {
		ui.start("Архивация…", true, func(ctx context.Context, report progressReport) func() {
			report.send(37, "Сжатие")
			ui.window.Synchronize(func() {
				if ui.progress.Value() != 37 || !ui.cancelButton.Visible() {
					t.Error("expected a measurable progress bar and a visible cancel button")
				}
				ui.window.Close()
			})
			<-ctx.Done()
			close(cleaned)
			return func() { t.Error("closing must not present a completion dialog") }
		})
	})
	ui.window.Run()
	select {
	case <-cleaned:
	default:
		t.Fatal("the window exited before the worker cleaned up")
	}
}
