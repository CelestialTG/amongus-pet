# Амонгасик — Among Us пет на рабочем столе

Красный крюмейт, который бегает по низу экрана над панелью задач, пугается курсора, прыгает, кувыркаются и оставляет пыль. Click-through окно поверх всего, без рамки и в таскбаре.

## Запуск

Скачай `bin/AmongUsPet.exe` (или `Амонгасик.exe`) и запусти двойным кликом.

- выход — правый клик по иконке в трее → **Выход**
- прыжок — двойной клик по иконке в трее или **Прыгнуть!**

## Сборка (Windows, PowerShell)

```powershell
powershell -ExecutionPolicy Bypass -File make-icon.ps1   # amongus.ico
powershell -ExecutionPolicy Bypass -File build.ps1       # bin/AmongUsPet.exe
```

Нужен .NET Framework 4.x csc (`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`) — без Electron и зависимостей.

## Что внутри

- `AmongUsPet.cs` — WPF, векторный крюмейт в `OnRender`, ~60fps через `CompositionTarget.Rendering`
- анимация: бег с фазой ног, боб, наклон от ускорения, squash & stretch при приземлении, дыхание в покое, случайные прыжки и кувырки 360°, пыль на ударах ног, стрики и послеобразы на скорости, тень под прыжком, убегание от курсора с пузырём «!»
- `make-icon.ps1` — мультиразмерная иконка ICO (16–256) из System.Drawing
- `build.ps1` — компиляция csc с `/win32icon`, без внешних пакетов
