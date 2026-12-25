# Assets

## Turntable images
`player/assets/*.png` were made from three source images (deck, tonearm, record) that the project owner generated with **Google Gemini**. They were then cut out, recoloured and cleaned up. Google's terms do not claim ownership of generated images, and no third-party photos or artwork were used. The images are released with the code under the MIT license in `LICENSE`.

The text engraved on the plate is not part of the images: it is drawn live by the app from `settings.json` (`"engraving"`), so anyone can put their own name, number or anything else there.

## Fonts
No font files are included. The page uses system fonts: Helvetica Neue (falls back to Arial) for the engraving, the system UI font for the song title, and Menlo for the hidden calibration view.

## Album art
Album covers are loaded at run time from the music app (Spotify's artwork links, Apple Music's artwork, or Windows' media controls) and are never stored in this repository.

## App icon

`icon/`, `macos/AppIcon.icns` and `windows/app.ico` are made from the app's own turntable images (the record and tonearm), like the rest of the artwork. The macOS icon follows Apple's grid (824 px rounded square in a 1024 canvas); the Windows icon holds 16 to 256 px sizes.
