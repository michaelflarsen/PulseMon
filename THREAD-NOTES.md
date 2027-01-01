# Tråd-noter: PulseMon + Qwen 35B Local

> Beskrivende noter så tråden (og fremtidige agenter) altid kan se hvad der er sket og hvorfor.

## Kontekst

- **PulseMon** — WPF/.NET 10 CPU/GPU-monitor. Kræver admin pga. GPU-sensorer.
  Kører på Windows 11 med AMD Radeon RX 9060 XT + iBoard "Radeon (TM) Graphics".
- **Qwen4-35B-A3B-Uncensored** kører lokalt via Ollama. Inferens lægger belastning
  på GPU'ens **Compute 0**-motor (ikke 3D — derfor så Michael den ikke i Joblisten).

## Løst i denne chat (27. dec 2026)

1. **Genstart med nyeste build** — taskkill giver "Adgang nægtet" fordi appen kører
   som admin. Løsning: `Start-Process taskkill -ArgumentList '/F','/IM','PulseMon.exe' -Verb RunAs`.

2. **Sensor-bug (vigtig)** — "GPU Core"-sensoren rapporterede ~0% mens Qwen kører.
   Fix i `Services/HardwareMonitorService.cs`: saml alle load-sensorer
   (`"GPU Core"`, `"D3D 3D"`, `"D3D Compute 0"`) fra **alle** GPU'er og vis max.

3. **To-GPU-bug** — appen fandt iBoard-GPU'en først og nåede aldrig RX 9060 XT
   (`break` i loop). Fikset af samme ændring.

4. **Ny feature: status-tænker** — levegnings-boks nederst i vinduet
   (`MainWindow.xaml` + `MainViewModel.BuildStatus()`). Appen beskriver selv hvad
   den ser, fx "GPU'en sveder — Qwen genererer tokens".

5. **Jobliste-forklaring** — "GPU"-kolonnen viser 3D/Graph-motoren, ikke Compute 0.
   Michael kan højreklikke på kolonne-header → "Vælg kolonner" → tilføj Compute 0.

## Værktøj

- **Probe-app:** `C:/VS_Code_projekt/_tools/probe` — printer alle
  LibreHardwareMonitor-sensorer live. Brug den når sensorenavne eller -adfærd ændrer sig.

## Næste idéer

- Auto-start med Windows
- Flere stats i status-boksen (temperatur, VRAM-forbrug)
- Undersøge om LibreHardwareMonitor nogensinde fanger AMD compute-load direkte