# Nebula SnapDesk

**Photo editor, clipboard and screenshots for office work**

**English** · [Türkçe](README.tr.md)

A light image viewer and editor for Windows with a frameless look. Open a stack of document photos in tabs, straighten and whiten them all at once, and save them in one go.

| Corners are found in every tab | The result, previewed before saving |
| --- | --- |
| ![Four document photos in tabs, corners marked on the first one](docs/images/en-corners.png) | ![The same page flattened to A4 and whitened, light theme](docs/images/en-preview.png) |

## Many images at once

1. **Open** several images: select, drop or paste them. Each one gets its own tab.
2. **Choose the settings** in the bar at the bottom: aspect ratio, orientation, size, **Perspective** and **Whiten**. They apply to all tabs, or only to this one.
3. **Check the tabs marked ⚠.** Their corners were not found with certainty. Drag the corners, then press Enter to confirm and go to the next one.
4. **Save all** writes every changed tab.

<img src="docs/images/en-save.png" alt="Save all options: location, file name, format, overwrite" width="420">

- Settings are not burned into the image until you save, so you can change the ratio or move a corner at any time. **Preview** shows the result.
- Corners you moved yourself are kept when you change the settings of all tabs.
- By default the originals are left alone and new files are written next to them (`invoice_edited.jpg`). Overwriting asks for confirmation.
- Memory use stays limited however many images are open: images not used recently are released and rebuilt when needed.

## Features

- **Perspective correction**: straightens a page photographed at an angle, as if it had been scanned.
- **Document enhancement**: evens out shadows, removes the yellow tint, whitens the paper and darkens the text while keeping coloured ink, header bands and pictures.
- **Crop** with fixed ratios (1:1, 4:3, 3:2, 16:9, A4), **resize** in pixels or percent, **rotate** and **flip**.
- **Mark up**: pen, highlighter and eraser, 6 colours, 3 widths. Hold Shift for straight lines.
- **Screenshots**: free-form, rectangle, window or full screen, from anywhere with Ctrl+PrtSc. Copied to the clipboard and opened in the editor.
- **System tray**: keeps running when closed (can be turned off). Click the icon for a screenshot, right-click for the menu.
- **Appearance**: light, dark or system theme; frosted glass, transparent, opaque or black frame.
- **Languages**: English and Turkish, switched in the settings without a restart.
- Opens PNG, JPEG, BMP, GIF, TIFF, ICO and WebP. Undo up to 30 steps per image.

**Good to know:** photo information such as date and location (EXIF) is not written to saved files. Only the first page of multi-page TIFF and the first frame of animated GIF files is opened; Save all never overwrites those.

## Keyboard shortcuts

Press **F1** in the app to see them.

| Key | Action |
| --- | --- |
| Ctrl+O · double-click the image | Open images |
| Ctrl+S / Ctrl+Shift+S | Save as / save all |
| Ctrl+C / Ctrl+V | Copy / paste |
| Ctrl+Z / Ctrl+Y | Undo / redo |
| Ctrl+Tab / Ctrl+Shift+Tab | Next / previous tab |
| Ctrl+W · middle-click the tab | Close tab or image |
| Ctrl+Shift+W | Close all tabs |
| ← / → | Previous / next tab; with a single image, previous / next image in the folder |
| Enter | Apply; with Perspective on, confirm the corners and go to the next ⚠ tab |
| Esc | Cancel |
| C · P · M · B · E | Crop · perspective · mark up · resize · enhance |
| L / R · H | Rotate left / right · flip |
| Ctrl + L / R / H, or Ctrl+click the button | Rotate or flip all tabs |
| K · V · S, 1 · 2 · 3 (mark up) | Pen · highlighter · eraser, line width |
| Ctrl+N / Ctrl+PrtSc | New screenshot / screenshot from anywhere |
| 1 · 2 · 3 · 4 (screenshot) | Free-form · rectangle · window · full screen |
| Mouse wheel · + / − | Zoom |
| Drag · middle button | Pan |
| F · Ctrl+0 / Ctrl+1 | Fit / 100% |
| F11 · double-click the frame | Full screen |

## Build

Windows and the .NET 10 SDK or later are required.

```
dotnet run --project NebulaSnapDesk
dotnet test
```

Settings are stored in `%AppData%\NebulaSnapDesk\settings.json`. Settings of the old Nebula Simple Photo Editor are copied on the first start. The look shared by the Nebula apps is described in [docs/DESIGN.md](docs/DESIGN.md) (Turkish). To add a language, translate `Localization/Strings.resx` as `Strings.<code>.resx`, then add the code to `Loc.Languages` and a button to the settings in `MainWindow.xaml`.
