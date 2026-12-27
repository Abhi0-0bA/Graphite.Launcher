# Responsiveness and high-refresh displays

Graphite's own flyouts use elapsed-time WPF animations: 160 ms opening, 110 ms closing, and 200 ms banner entry. The animator requests the active display's configured refresh rate, where available, and respects the Windows animation preference. No continuous high-frequency polling loop is used to animate the UI.

PowerToys owns the Dock renderer. WPF, Desktop Window Manager, display drivers, display mode and available GPU resources determine actual presentation cadence. A 120/144/240/360 Hz mode is supported as an animation request, not a guaranteed measured frame rate.

## Software rendering

Graphite selects WPF software rendering before the first UI surface is created. The editor keeps a bounded cache of file-backed previews and updates only the affected icon or label when editing. During a transition, panels up to 1.5 million physical pixels can use a temporary bitmap cache. It is released when the animation finishes. Larger surfaces avoid that extra allocation.

Running Applications remains in the catalog even when disabled. Graphite batches Windows foreground, show, hide and destroy events for 45 ms. A four-second fallback scan catches missed changes. With no pins and running apps hidden, polling stops. Each scan resolves the executable and app identity once per process, even for multiple windows.

## Work reduction

- Retain unchanged quick-panel row visuals, scroll position and controls; show the shell before loading data.
- Serialize volume changes, coalesce wheel bursts, throttle slider writes and avoid competing refreshes.
- Listen for media metadata and notification changes; retain periodic fallback reads for reliability.
- Refresh power/network status on change with a slower fallback, avoid redundant Dock property updates, reuse generated icon files and cache quiet-mode display reads. Banner delivery still reads the latest quiet-mode policy.
- Check Dock hover targets more frequently only while over the host; leave existing global dismissal behavior intact.

## Device validation

Test Release builds on 60, 120, 144, 240 and 360 Hz displays, including mixed-refresh monitors, with Windows animations both enabled and disabled. Measure warm/cold panel activation, rapid Win-key presses, volume wheel/slider bursts, media changes, notifications and scroll retention; sample median and 95th-percentile activation latency and presentation intervals with Windows performance tooling. Compare idle CPU and memory on battery and AC over at least ten minutes. Verify no stale notification policy, stuck panels or missed control actions.

These are validation targets; no hardware presentation or latency measurements are claimed by this change.
