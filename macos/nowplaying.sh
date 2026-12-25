#!/bin/bash
# Prints: player<US>state<US>title<US>artist<US>album<US>artURL<US>position<US>duration<US>volume  (US = unit separator, ASCII 31)
# Apple Music artwork is cached in $HM_CACHE (set by the app)
DIR="${HM_CACHE:-$HOME/Library/Caches/HannibalMusic}"; mkdir -p "$DIR"
/usr/bin/osascript <<APPLESCRIPT
set US to ASCII character 31
if application "Spotify" is running then
  tell application "Spotify"
    try
      set pState to player state as string
      set tName to name of current track
      set tArtist to artist of current track
      set tAlbum to album of current track
      set tArt to artwork url of current track
      return "spotify" & US & pState & US & tName & US & tArtist & US & tAlbum & US & tArt & US & ((player position) as string) & US & (((duration of current track) / 1000) as string) & US & ((sound volume) as string)
    end try
  end tell
end if
if application "Music" is running then
  tell application "Music"
    try
      set pState to player state as string
      set tName to name of current track
      set tArtist to artist of current track
      set tAlbum to album of current track
      set tid to persistent ID of current track
      set f to "$DIR/cover-" & tid & ".jpg"
      if not (do shell script "test -f " & quoted form of f & " && echo y || echo n") is "y" then
        do shell script "rm -f " & quoted form of "$DIR" & "/cover-*.jpg"
        set d to raw data of artwork 1 of current track
        set fh to open for access (POSIX file f) with write permission
        write d to fh
        close access fh
      end if
      return "music" & US & pState & US & tName & US & tArtist & US & tAlbum & US & "cover-" & tid & ".jpg" & US & ((player position) as string) & US & ((duration of current track) as string) & US & ((sound volume) as string)
    end try
  end tell
end if
return "none" & US & "stopped" & US & "Not Playing" & US & "Spotify" & US & "" & US & ""
APPLESCRIPT
