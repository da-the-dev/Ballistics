# Changelog

Notes for 1.10.2 and earlier are on the [releases page](https://github.com/da-the-dev/Ballistics/releases).

## Unreleased

Printed cards can now be dragged properly over your book.

- A card stays under your cursor, on either page, whether you're holding the book or it lies on the map.
- You can leave a card on the left page.
- Clicking a card takes the card, and no longer the book under it as well.

## 1.11.1

The gunnery guide has caught up with 1.11.0. There is nothing else new.

- A new sheet explains your book: its two pages, how to write on it, and how to leave it on the map.
- A new sheet shows how to add and multiply on the crank calculator. It replaces the worked elevation example and the
  wind sheet.
- The guide now mentions that you can drag the crank round.

## 1.11.0

The clipboard is now a book, and working a shot by hand has been rebuilt around it.

### The book

- The game's clipboard is now the right page of an open book. Your notes, markers and printed cards work as before.
- The left page is the fire mission. Caps Lock shows the right page as before, and Tab brings up the whole book.
- You can put the book down on the map station. Drag it there by its rim, and click the rim to take it back.

### Working by hand

- The fire mission sheet now sets out each sum with the looked-up numbers filled in. You type the answers, and a red
  bracket marks what to do next. Nothing checks them for you.
- Click a map measurement on the right page to get your range and bearing. A red line under it shows it can be clicked.
- New: a wind wheel on the gunnery desk. Point its needle at your target and it gives you the two numbers to multiply
  the book's wind columns by.
- At the desk, point at the book to bring it forward. Point at the bottom of the screen to bring up the crank
  calculator.
- You can now drag the crank round as well as click it. It squeaks, and the counter wheels click as they turn.

### Other changes

- The gunnery report now names the target it judged your shot against.
- The default battery latitude is now 40° north (Spain), down from 50°. If you have played an earlier version, your
  saved setting stays at 50. To change it, edit `Latitude` in `UserData/MelonPreferences.cfg` or use ModLoader.
- The gunnery guide's sheets show the new steps.
