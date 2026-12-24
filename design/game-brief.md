# Game Brief: How they build the Villages

## In your words
Das Spiel soll How they build the Villages heißen. Recherchiere bitte genau darüber wie die menschen früher primitiv dörfer gbaut haben und setzte es spielerisch in loe poly grafik um. baue spielmechaniken von how they build the pyramids ein. das man den fortschritt merkt.

**Pitch:** Du baust mit Steinbeil, Lehm und Schilf ein Steinzeitdorf Teil für Teil auf, vom Jägerlager bis zum Dorf mit Palisade, und jedes fertige Haus bringt neue Bewohner, die mitbauen.

**Genre:** First-Person-Aufbauspiel mit Automatisierung

**Controls:** WASD, Maus, Leertaste · LMB halten: ernten, ablegen, nehmen, setzen · RMB halten: am Werkplatz mithelfen · Q: ablegen · Tab: Dorf (Verbesserungen, Aufgaben) · Esc: Menü

**Question:** Macht das Setzen Teil für Teil Spaß, bis die Bewohner übernehmen? *(guessed)*

**Hooks:** Man sieht jedes einzelne Teil des Dorfes, das man selbst gesetzt hat, in der echten Baureihenfolge.

**Intent:** soft or no failure *(inferred (strong): wie im Pyramiden-Spiel führt Erschöpfung nur zum Aufwachen am sicheren Ort)*

## Look and references
- Look: warmes, flach schattiertes Low-Poly. Palette: Wiese `#7FA650`, Laub `#4F7F3A`, Eiche `#8A5F3C`, Reet `#D8B45A`, Lehm `#C08A5A`, Wasser `#4FA3B5`, Akzent `#F2B134`. Muster auf Holz, Reet, Lehm und Stein sind gerechnet, keine Fototexturen. Morgens und abends fällt warmes Licht in Strahlen, nachts leuchten Feuer, fertige Häuser, Mond und Sterne. *(guessed)*
- Bauten: Reet liegt in ausgefransten Lagen, Giebel schließen bis auf ein Rauchloch, der Ofen ist eine runde Kuppel. Ist ein Haus fertig, ziehen Dinge ein: First, Türfell, Schädel über der Tür, Brennholz, Bank, Mahlstein, Betten, Herd.
- Menüs: jedes Fenster ist eine Hausfront aus Reetdach, Pfosten und Lehmwand, Knöpfe sind Bohlen, Balken sind Palisaden. Das eigene Dorf steht als kleines Modell aus den echten Bauteilen in Pause, Spielständen und Dorffenster. Alles ist gezeichnet (Look.cs). Schriften: Skranji und Alegreya Sans, beide OFL.
- References: How they build the pyramids (Kreislauf, Freischaltungen, Helfer, Meilensteine).
- View: 3D · Camera: First Person

## First minute
Du stehst am Lagerfeuer zwischen zwei gelb leuchtenden Hütten-Umrissen. Du fällst einen Baum, trägst zwei Stämme zurück und setzt sie. Jedes Teil rastet ein, bringt Muscheln und zählt hoch. Nach zehn Stangen steht das Gerüst, dann folgt das Schilf vom See.

## Challenge
Kälte ist der Druck, wie die Hitze im Original: nach etwa zehn Minuten ohne Feuer oder fertiges Haus wirst du ohnmächtig, wachst am Feuer auf und verlierst nur, was du trägst. Nachts geht es schneller.

## Core loop
- Rohstoff ernten, am Werkplatz verarbeiten (20 s, Mithelfen beschleunigt), tragen, setzen
- Jedes Teil bringt Muscheln, Meilensteine bringen mehr
- Muscheln kaufen Verbesserungen; fertige Häuser bringen Bewohner, die ganze Arbeitsketten übernehmen
- Eine fertige Epoche schaltet die nächste mit größeren Häusern und neuen Techniken frei

## Goal & fail state
- Ziel: alle vier Epochen fertig bauen. Danach bleibt das Dorf frei begehbar.
- Kein endgültiges Verlieren; Ohnmacht kostet nur die getragene Last.

## Epochen und Quellen
| Epoche | Bauten | Beleg |
|---|---|---|
| Lager, um 7800 v. Chr. | 2 Rundhütten: Stangen, Schilf | Howick: Birkenstangen-Gerüst, Dach wohl Rasensoden, evtl. mit Reet [1] |
| Erste Bauern, um 5500 | Langhaus, Backofen | 5 Pfostenreihen, davon 3 tragend innen [2]; Reihenfolge Gerüst, Reetdach, Flechtwand, Lehm [3] |
| Dorf, um 5200 | 2 Langhäuser, Brunnen | Eichenbohlen, Fälldaten 5206 bis 5098 v. Chr. [4] |
| Geschütztes Dorf, um 5000 | Großes Langhaus, Palisade | Häuser bis 45 m; einzelne Dörfer zeitweise mit Palisade und Graben [5] |

Weitere Fakten im Spiel: Eiche mit Steinbeil in etwa 20 Minuten gefällt [6]; Lehm mit Sand und Häcksel [3]; Lehmgruben direkt neben dem Haus [5]; Spondylus-Muscheln vom Mittelmeer wurden weit getauscht [5].

Bewusst vereinfacht: Die Zeiten sind stark gerafft, die Häuser kürzer, ein Teil steht für viele, und dass Muscheln Geld waren, ist nicht belegt. Der Lehmofen ist typisch jungsteinzeitlich, seine Form hier ist frei gestaltet.

1. https://archaeologicalresearchservices.com/projects/howick/
2. https://www.cambridge.org/core/journals/proceedings-of-the-prehistoric-society/article/abs/linear-pottery-culture-houses-reconstruction-and-manpower/55DFDD359A620D04364DB6CDA64CA589
3. https://exarc.net/ark:/88735/10205
4. https://www.kommunikation.uni-freiburg.de/pm/2012/forst-tegel-brunnen-jahrringdatierung.pdf
5. https://en.wikipedia.org/wiki/Linear_Pottery_culture
6. https://www.universiteitleiden.nl/en/research-dossiers/making-and-creating-with-ages-old-knowledge/reconstructing-houses-from-the-stone-age

## Features
- [x] Ernten, Verarbeiten, Tragen, Setzen mit sichtbarem Bauplan
- [x] Vier Epochen mit acht Bauten und Palisade
- [x] Muscheln, Meilensteine, sieben Verbesserungen, Kraft steigt durch Arbeit
- [x] Bewohner mit Aufgaben
- [x] Kälte, Tag und Nacht
- [x] Speichern, Startmenü
- [x] Titelbild, Pausenmenü, fünf Spielstände
- [x] Einstellungen: Grafik, Ton, Maus, freie Tastenbelegung
- [x] Leise Musik, die mit den Epochen wächst, und Naturgeräusche (Geräusche, Harfe, Trommel und Marimba mit earshot gerechnet, Flöte und Melodie im Code)
- [x] Grafik in elf Stufen, je nach Qualität (Niedrig, Mittel, Hoch) abgestuft:
  1. Boden mit Relief, See mit Wellen
  2. Bäume aus wachsenden Ästen (fraktal), vier Arten
  3. Ausgeschnittene Blätter und Gräser
  4. Gerechnete Muster für Rinde, Holz, Reet, Lehm, Stein, Fell
  5. Weiche Schatten, die mit dem Abstand breiter werden
  6. Dunklere Ecken, wo Dinge sich berühren
  7. Spiegelung im See
  8. Strömung, Schaum und Kräuselung auf dem See
  9. Rauch, Funken, Späne, Laub, Glühwürmchen
  10. Lichtstrahlen, Morgendunst, Himmel mit Sonne, Mond und Sternen
  11. Leuchten um echte Lichtquellen

## Out of scope
- Förderbänder, Antriebsnetz, Fernbau, Händler, Minispiele, Koop, Gamepad, weitere Sprachen: erst nach dem ersten Spielen

## Build order
1. Rundhütte von der Ernte bis zum letzten Teil
2. Werkplätze und Langhaus
3. Bewohner, Verbesserungen, weitere Epochen
4. Klang, Licht, Feinschliff
