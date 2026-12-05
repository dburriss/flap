# Third-party notices

`Flap.Console` bundles nine FIGlet fonts (`standard`, `small`, `mini`, `digital`, `lean`, `big`, `script`,
`slant` and `banner`) as text inside the library (`FigletData.fs`). They come from the FIGlet distribution
(<https://github.com/cmatsuoka/figlet>, `fonts/`), which is distributed under the licence below.

## Changes made to the fonts

Each font was trimmed to the glyphs for ASCII 32 to 126 and the seven German characters (the rest of the
original file, such as Latin-1, Latin-2, Greek, Cyrillic and Katakana glyphs, was removed), and a comment line
saying so was added. `digital` was also made pure ASCII: its hardblank (an invisible character) became `¤`,
which prints as a space, and its German characters are drawn without their marks. The original comment lines
of each font (authors, dates, permissions) are kept in the font's text and are readable through
`FigletFont.FontComments`.

## The fonts

| Font | Author, as the font's own comment says |
|---|---|
| `standard` | Glenn Chappell and Ian Chai (3/93); modified for FIGlet 2.2 by John Cowan; modified by Paul Burton (12/96) and Patrick Gillespie (2012) |
| `small` | Glenn Chappell (4/93), based on Standard; modified by Paul Burton |
| `mini` | Glenn Chappell (4/93); modified by Paul Burton |
| `digital` | Glenn Chappell (1/94), based on Bubble; enhanced by John Cowan; modified by Paul Burton |
| `lean` | Glenn Chappell (4/93); modified by Paul Burton |
| `big` | Glenn Chappell (4/93), based on Standard; Greek characters by Bruce Jakeway (removed here); modified by Paul Burton |
| `script` | Glenn Chappell (4/93); modified by Paul Burton |
| `slant` | Glenn Chappell (3/93), based on Standard; modified by Paul Burton |
| `banner` | Ryan Youck, from the Unix `banner` program (version 2); Katakana by Vinney Thai and Cyrillic from the `koi8x8` BDF font (both removed here); merged by John Cowan; modified by Paul Burton. Its comment says "I am not responsible for use of this font". |

The fonts by Glenn Chappell carry this permission: "Permission is hereby given to modify this font, as long as
the modifier's name is placed on a comment line." The modification above is named in each font's comment lines
(*Trimmed to ASCII 32-126 ... bundled in Flap.Console*).

## FIGlet licence

```
Copyright (C) 1991, 1993, 1994 Glenn Chappell and Ian Chai
Copyright (C) 1996, 1997, 1998, 1999, 2000, 2001 John Cowan
Copyright (C) 2002 Christiaan Keet
Copyright (C) 2011 Claudio Matsuoka
All rights reserved.

Redistribution and use in source and binary forms, with or without
modification, are permitted provided that the following conditions
are met:

1. Redistributions of source code must retain the above copyright
   notice, this list of conditions and the following disclaimer.
2. Redistributions in binary form must reproduce the above copyright
   notice, this list of conditions and the following disclaimer in the
   documentation and/or other materials provided with the distribution.
3. Neither the name of the copyright holders nor the names of their
   contributors may be used to endorse or promote products derived
   from this software without specific prior written permission.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS
"AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT
LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS
FOR A PARTICULAR PURPOSE ARE DISCLAIMED. IN NO EVENT SHALL THE
COPYRIGHT HOLDERS OR CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT,
INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING,
BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS
OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND
ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR
TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE
USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
```
