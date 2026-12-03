# Tutorial: from album pages to finished photos

This walks through one small project from start to finish: three scanned album pages with twelve old prints on
them, some faded, some damaged, one stuck in sideways. Each step shows what you see and what to do.

![An album page as scanned, and the four restored photos taken from it](images/hero-before-after.webp)

A PhotoCropper project is a folder. Each of the three stages writes its own files there and never changes the
ones before it, so you can go back to any stage at any time:

| Stage | What you do | What it writes |
|---|---|---|
| **1 Scan** | Scan album pages or import scan files | `RawScans/`: the pages exactly as scanned |
| **2 Crops** | Check the box around each photo and fix the few that need it | `Cropped/`: one lossless PNG per photo, straightened and turned upright |
| **3 Finish** | Restore colours, clean dust, repair damage | `Final/`: the photos to keep, as JPEG or PNG with metadata |

Everything is saved as you go. There is no Save button.

> The sample photos in this tutorial are public domain; see [image credits](images/CREDITS.md).

**Not installed yet?** Get the installer for Windows or Linux from the [download links](../README.md#download).

**Contents:** [1. Start a project](#1-start-a-project) · [2. Scan the pages](#2-scan-the-pages) ·
[3. Check the crops](#3-check-the-crops) · [4. Restore and finish](#4-restore-and-finish) ·
[5. Send to the archive](#5-send-to-the-archive) · [6. Share an offline gallery](#6-share-an-offline-gallery) ·
[Tips](#tips) · [Keyboard shortcuts](#keyboard-shortcuts)

---

## 1. Start a project

Every launch begins at the start screen.

![The start screen: New project, Open project, Restore photos only, Create offline gallery, and the recent projects](images/01-start-screen.webp)

- **New project**: give it a name (for example the album's) and a location. The folder is created for you.
- **Open project**: continue a project folder from somewhere else.
- **Restore photos only**: for photos that are already cropped (from a phone, another program, an earlier
  scan). It skips straight to step 3.
- **Create offline gallery**: turn any folder of photos into a page to share (see [step 6](#6-share-an-offline-gallery)).
- **Recent projects** shows each one with a thumbnail and how far it got. Click one to continue it.
- **Send to archive…** copies the finished photos of many projects at once (see [step 5](#5-send-to-the-archive)).

The project's name on the top bar brings you back here to switch projects.

## 2. Scan the pages

![The Scan stage: the selected page shown large with the photos found on it outlined, and the list of scans](images/02-scan-stage.webp)

Put a page on the scanner and click **Scan** (or press `F5`). The ⚙ next to it sets up the scanner and the
resolution: 300 DPI suits ordinary prints, 600 DPI small ones or ones you may want to enlarge. If you already
have scan files, use **Import scans…** or drag them onto the window.

Each new scan is shown large with the photos found on it outlined, so you can see right away whether the page
went well:

- **Rescan** scans the page again and puts the new scan in its place (useful if a photo moved or the lid
  wasn't closed).
- **Discard** removes the scan and its photos (click twice to confirm).
- The list on the right shows every scan with how many photos it has. A red warning means **no photos were
  found**; you'll fix that in the next step.

You don't have to finish scanning first: you can move between stages whenever you like.

## 3. Check the crops

Click **2 Crops** on the top bar (or **Adjust crops** on a scan). The scan is on the left with a box around each
photo; the photos as they will be cropped are on the right. `↑` / `↓` or the ◀ ▶ buttons move between scans.

![The Crops stage: four boxes on a salmon album page and the four cropped photos on the right](images/03-crops-stage.webp)

Most scans need nothing. The stage bar's **"3 of 3 scans checked"** only counts scans that have been looked at
by the detector; you don't have to open every one, and scans you never open are cropped automatically when you
go to Finish.

Look at the boxes and the thumbnails on the right. In this page, one thing is wrong: **the church's box cuts off
its sky** (thumbnail #3). The pale sky was taken for the page. See the next section.

If a photo comes out sideways or upside down, select it and click **Rotate 90°** (or press `R`) until it's
upright. Automatic orientation gets most photos right (it looks for faces, sky and landscape), but not all.

### Fix a box that's wrong

Click inside the box to select it, click its **red ×** to delete it, then **click the photo**: the app finds the photo under your click and gives
it a new box. Clicking any photo that has **no box** adds one the same way.

![After clicking the photo again: the church's box now includes the sky](images/07-crops-find-photo.webp)

You can also fix a box by hand. **Click inside it** to select it: the selected box shows its handles (the other
boxes are just a thin line around their photo, so their edges stay easy to see). Then:

- drag a **corner** to resize it (a magnifier shows the edge while you drag),
- drag the **blue circle** above it to turn it,
- click the **red ×** to delete it (for example a box around something that isn't a photo).

`Ctrl+Z` undoes any change.

### When no photos are found: draw the boxes yourself

Most pages work even when they're far from plain white. Here the photos are on a dark grey page, and all four
are found:

![A dark grey album page with all four photos boxed](images/04-crops-dark-page.webp)

Some pages still defeat the automatic detection. First try **clicking each photo**, as above. Then try
**Auto-Tune**, which searches for detection settings that work on this scan. If that doesn't help, **click and
drag** on the scan to draw a box around each photo. The box doesn't have to be exact; you can fix its corners
afterwards.

### Photos stuck in sideways

Photos that are turned on the page are turned upright for you. The father and daughter below are sideways on the
scan but upright in the cropped photo (#1):

![A page with a photo stuck in sideways; its cropped photo is upright](images/08-crops-auto-orient.webp)

**Review Photos** shows every photo full-size, one after another, which is the quickest way to check orientation
across a whole album: `→` or `Space` for the next, `R` to rotate, `Delete` to drop one, `Esc` to go back.

## 4. Restore and finish

Click **3 Finish**. Every cropped photo is here as a card, labelled with the kind of print it is: black & white,
sepia, faded colour or colour. The chips above the grid show one kind at a time.

![The Finish stage: a grid of the twelve cropped photos, each with its type and settings](images/09-finish-grid.webp)

### Restore many photos at once

Click **Select All** (or Ctrl+click / Shift+click photos, or tick their boxes). A bar appears with what you can
do to all of them. **Suggested by type** gives each one the preset that suits its kind of print:

![Every photo selected; Suggested by type has turned on restoration and dust removal for all of them](images/10-finish-suggested.webp)

The other buttons on the bar apply one preset to all selected photos, turn automatic restoration, dust removal or
border trimming on or off, rotate them, or export just those photos.

### Look at one photo closely

Click a photo to open it in the editor. The divider shows the photo **before** (left) and **after** (right,
exactly as it will be exported); drag it, or hold `Space` to see the original. Zoom with the mouse wheel, and use
`←` / `→` or the filmstrip to move between photos.

![The editor with a faded colour photo: washed-out on the left, restored on the right](images/11-finish-editor.webp)

On the right:

- **Presets** for common kinds of print.
- **Border: Trim white border** leaves out a print's white or cream border; **Adjust** lets you set exactly what
  is kept.
- **Automatic: Auto restore** fixes colour casts, contrast and faded colours, at the strength you choose.
  **Photo type** decides whether a black-and-white print keeps its tone (sepia) or becomes neutral grey.
- **Remove Dust & Scratches** cleans specks and hairs.
- **Adjustments**: brightness, contrast, warmth, tint and saturation by hand.

### Repair damage

Prints with stains, tears or flaking need the **Repair brush**:

![A badly damaged black-and-white portrait in the editor](images/12-finish-damaged.webp)

![The repair brush, with its size and Quick or AI fill](images/13-finish-repair-brush.webp)

Paint over the damage and it is filled in from its surroundings. **Quick** fill suits scratches, creases and
small stains. **AI** fill continues the picture (walls, sky, grass, clothing) and is better for large damage and
torn corners; it needs a one-time 208 MB download and runs on your computer. Strokes are kept with the photo, so
you can undo or clear them later.

### Export

Click **Export to Final**. The photos are written to the project's `Final/` folder, and each card shows
**Exported**. **Open Final folder** takes you there.

![Every photo marked Exported](images/14-finish-exported.webp)

Each photo is named after the project, its type, the scan it came from and its place on that scan:

```text
Family album_1 BW_0002_001.jpg
Family album_1 BW_0002_002.jpg
Family album_2 Sepia_0001_003.jpg
Family album_3 Colour_0001_001.jpg
```

So in a folder, a photo viewer or the [offline gallery](#6-share-an-offline-gallery), the photos come grouped:
black & white first, then sepia, then colour (faded colour counts as colour), whatever order you scanned them in.
Photos from different projects never get the same name, so you can put them together in one folder.

### Fix a photo's type

The type is worked out from each photo, and now and then it's wrong: in this album the couple (`scan_0001_p04`) is
a colour slide that comes out as **Sepia**. Right-click the photo and choose its type under **Photo type**; with several photos marked, it
changes all of them. **Automatic** works it out again.

![Right-clicking a photo: the Photo type menu with Black & white, Sepia, Faded colour, Colour and Automatic](images/15-finish-photo-type.webp)

The photo's name changes on the next export; until then, the count next to the buttons shows how many are
waiting to be renamed ("1 to rename").

If you change a photo later (a crop, a setting, a repair), its card shows **Changed since export**, and the next
export only writes the photos that changed. Format, quality, file names and the year written into the photos'
metadata are in **Settings → Export settings…**. If you change how files are named there, the next export renames
the photos already in `Final/`.

## 5. Send to the archive

When an album is done, its photos usually go into a family archive: one folder that holds the photos of every
album. **Send to archive…** (in Finish, or on the start screen for many projects at once) copies the project's
`Final/` folder into the archive, in a folder named after the project.

![Send to archive: the archive folder, the project with its 12 finished photos, and the result: 12 copied](images/16-send-to-archive.webp)

- **Choose…** the archive folder once; it is remembered.
- The project list starts with your recent projects. **Add projects from a folder…** adds every project in a
  folder, which is the quick way to archive many old albums. **Not archived yet** ticks only the ones that are new.
- The name the folder gets in the archive can be changed in each row.
- Sending again copies only what's new or changed. If the folder is already there, you're asked whether to update it
  or make a new one.

The project itself is not changed: it is copied, never moved.

## 6. Share an offline gallery

**Create offline gallery** on the start screen turns a folder of photos (an archived album, or the whole archive)
into a `gallery.html` page next to them. It opens in any browser, needs no internet and no program, so you can
put the folder on a USB stick or a shared drive and send it to the family. Every folder with photos in it becomes
an album.

![The offline gallery: the album's twelve photos, black & white first, then sepia, then colour](images/17-offline-gallery.webp)

Choose its title and its look (**Classic** or **Photo album**). If you add or remove photos later, create it again.

---

## Tips

- **Scan at 300 DPI** for normal prints; 600 DPI for small prints or anything you may want to print larger.
- **Leave a gap between photos** on the scanner bed when you can; touching photos are harder to separate.
- **Close the lid** or put a sheet of plain paper behind loose prints so the background is even.
- **Back up `RawScans/`**: everything else can be made again from it.
- Have many albums to do at once, or scans already on disk? The [command line](CLI.md) crops and restores whole
  folders unattended, and can add them to a project you then check in the app.
- Press `F1` in the app for the full help.

## Keyboard shortcuts

Every action has a button; these keys are shortcuts for the frequent ones.

| Where | Key | Does |
|---|---|---|
| Anywhere | `F1` | Help |
| | `F5` | Scan a page |
| | `Ctrl+Z` / `Ctrl+Y` | Undo / redo the last photo edit (delete, rotate, box edit, drawn box, refine) |
| | `Esc` | Close the dialog, overlay or mode |
| Crops | `↑` / `↓` | Previous / next scan |
| | `←` / `→` | Previous / next photo of the scan |
| | `R` | Rotate the selected photo(s) 90° clockwise |
| | `Delete` | Delete the selected photo(s) |
| | `Space` (hold) | Compare with the photo before orientation fixes |
| | `Ctrl+A` | Select all photos |
| | `Ctrl` + mouse wheel | Zoom the scan around the pointer |
| Review Photos | `→`, `Space` or mouse wheel / `←` | Next / previous photo |
| | `R` | Rotate 90° clockwise |
| | `Delete` | Delete the photo |
| | `Esc` or double-click | Back to Crops, on this photo's scan |
| Refine Edges | `Enter` / `Esc` | Accept / cancel the new crop |
| Finish editor | `←` / `→` | Previous / next photo |
| | `R` | Rotate 90° clockwise |
| | `Space` (hold) | Show the original |
| | `Esc` | Back to the photo grid |
