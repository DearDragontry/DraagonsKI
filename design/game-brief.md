# Game Brief: Thatchfolk

> Bis 25.12.2026 hieß das Spiel „How they build the Villages“. Der neue Name steht für die Leute unter dem Reetdach (thatch, folk); im Steam-Shop gab es am 25.12.2026 keinen Treffer dafür. Das ist keine Markenrecherche.

## In your words
Das Spiel soll How they build the Villages heißen. Recherchiere bitte genau darüber wie die menschen früher primitiv dörfer gbaut haben und setzte es spielerisch in loe poly grafik um. baue spielmechaniken von how they build the pyramids ein. das man den fortschritt merkt.

**Pitch:** Du baust mit Steinbeil, Lehm und Schilf ein Steinzeitdorf Teil für Teil auf, vom Jägerlager über das Dorf mit Palisade bis zum Fachwerkhaus, und jedes fertige Haus bringt neue Bewohner, die mitbauen.

**Genre:** First-Person-Aufbauspiel mit Automatisierung

**Controls:** WASD, Maus, Leertaste · LMB halten: ernten, ablegen, nehmen, setzen · RMB halten: am Werkplatz mithelfen · Q: ablegen · Tab: Dorf (Verbesserungen, Aufgaben) · Esc: Menü

**Question:** Macht das Setzen Teil für Teil Spaß, bis die Bewohner übernehmen? *(guessed)*

**Hooks:** Man sieht jedes einzelne Teil des Dorfes, das man selbst gesetzt hat, in der echten Baureihenfolge.

**Intent:** soft or no failure *(inferred (strong): wie im Pyramiden-Spiel führt Erschöpfung nur zum Aufwachen am sicheren Ort)*

## Look and references
- Look: warmes, flach schattiertes Low-Poly. Palette: Wiese `#7FA650`, Laub `#4F7F3A`, Eiche `#8A5F3C`, Reet `#D8B45A`, Lehm `#C08A5A`, Wasser `#4FA3B5`, Akzent `#F2B134`. Muster auf Holz, Reet, Lehm und Stein sind gerechnet, keine Fototexturen. Morgens und abends fällt warmes Licht in Strahlen, nachts leuchten Feuer, fertige Häuser, Mond und Sterne. *(guessed)*
- Bauten: Reet liegt in ausgefransten Lagen, Giebel schließen bis auf ein Rauchloch, der Ofen ist eine runde Kuppel. Ist ein Haus fertig, ziehen Dinge ein: First, Türfell, Schädel über der Tür, Brennholz, Bank, Mahlstein, Betten, Herd.
- Menüs: jedes Fenster ist eine Hausfront aus Reetdach, Pfosten und Lehmwand, Knöpfe sind Bohlen, Balken sind Palisaden. Das eigene Dorf steht als kleines Modell aus den echten Bauteilen in Pause, Spielständen und Dorffenster. Alles ist gezeichnet (Look.cs). Schriften: Skranji und Alegreya Sans, beide OFL. Sprache: Englisch, Deutsch wählbar (Resources/de.txt).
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
- Ziel: alle sechs Epochen fertig bauen. Danach bleibt das Dorf frei begehbar.
- Kein endgültiges Verlieren; Ohnmacht kostet nur die getragene Last.

## Epochen und Quellen
| Epoche | Bauten | Beleg |
|---|---|---|
| Lager, um 7800 v. Chr. | 2 Rundhütten: Stangen, Schilf | Howick: Birkenstangen-Gerüst, Dach wohl Rasensoden, evtl. mit Reet [1] |
| Erste Bauern, um 5500 | Langhaus, Backofen | 5 Pfostenreihen, davon 3 tragend innen [2]; Reihenfolge Gerüst, Reetdach, Flechtwand, Lehm [3] |
| Dorf, um 5200 | 2 Langhäuser, Brunnen | Eichenbohlen, Fälldaten 5206 bis 5098 v. Chr. [4] |
| Geschütztes Dorf, um 5000 | Großes Langhaus, Palisade | Häuser bis 45 m; einzelne Dörfer zeitweise mit Palisade und Graben [5] |
| Handwerkerdorf, um 4900 | Getreidespeicher, Tiergehege, Werkstatt mit Brennofen, Versammlungshaus | Goseck: Kreis aus Palisaden, etwa 4900 bis 4600 v. Chr., mit Rinderschädeln und Hornzapfen [7]; Speicher mit erhöhtem Boden auf gekerbten Steinen in Dhra', Jordanien [8] |
| Fachwerkhaus, um 1300 n. Chr. | Fachwerkhaus nach Adrians Vorlage | Heugasse 3 in Esslingen, 1261/62 datiert [9]; Dachziegel im 13. Jh. zuerst in Städten, spätestens ab dem 15. Jh. gegen Brände vorgeschrieben [10] |

Weitere Fakten im Spiel: Eiche mit Steinbeil in etwa 20 Minuten gefällt [6]; Lehm mit Sand und Häcksel [3]; Lehmgruben direkt neben dem Haus [5]; Spondylus-Muscheln vom Mittelmeer wurden weit getauscht [5].

Bewusst vereinfacht: Die Zeiten sind stark gerafft, die Häuser kürzer, ein Teil steht für viele, und dass Muscheln Geld waren, ist nicht belegt. Der Lehmofen ist typisch jungsteinzeitlich, seine Form hier ist frei gestaltet. Zwischen der fünften und sechsten Epoche liegen rund 6000 Jahre, die das Spiel überspringt. Der Rundspeicher kommt aus dem Nahen Osten und ist dort viel älter. Ahnensteine, geschnitzte Säulen und Wandmuster sind erfunden, ebenso der gemauerte Schornstein und die Glasfenster an einem Haus auf dem Land um 1300: Sie folgen der Bildvorlage.

1. https://archaeologicalresearchservices.com/projects/howick/
2. https://www.cambridge.org/core/journals/proceedings-of-the-prehistoric-society/article/abs/linear-pottery-culture-houses-reconstruction-and-manpower/55DFDD359A620D04364DB6CDA64CA589
3. https://exarc.net/ark:/88735/10205
4. https://www.kommunikation.uni-freiburg.de/pm/2012/forst-tegel-brunnen-jahrringdatierung.pdf
5. https://en.wikipedia.org/wiki/Linear_Pottery_culture
6. https://www.universiteitleiden.nl/en/research-dossiers/making-and-creating-with-ages-old-knowledge/reconstructing-houses-from-the-stone-age
7. https://www.emuseum-himmelswege.de/en/dig-deeper/the-goseck-site und https://www.mdr.de/wissen/archaeologie-fruehgeschichte/kreisgrabenanlage-goseck-opferkult-und-astronomie-104.html
8. https://pmc.ncbi.nlm.nih.gov/articles/PMC5999217
9. https://www.stuttgarter-zeitung.de/lokales/esslingen/rekordverdaechtiges-fachwerk-in-esslingen-warum-eine-historische-sensation-beinahe-unerkannt-geblieben-waere-79002472.html
10. https://www.spessartprojekt.de/forschung/ausgrabungen/der-graefenberg-bei-rottenberg/der-graefenberg-bei-rottenberg-funde/der-graefenberg-funde-dachziegel

## Features
- [x] Ernten, Verarbeiten, Tragen, Setzen mit sichtbarem Bauplan
- [x] Sechs Epochen mit 13 Bauten und Palisade; Stein und Dachziegel als neue Waren. Ältere Spielstände laden weiter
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
- [x] Zweite Grafikrunde nach Adrians Liste:
  1. Felsen aus Abstandsfeldern (make_rocks.py) statt runder Klumpen
  2. Säulen, Figuren und Marmor, übertragen aufs Dorf: geschnitzte Eichensäulen und Ahnensteine mit Adern am Versammlungshaus
  3. Efeu an Fachwerkhaus und Felsen
  4. Feuerkörbe, Laternen, Leinenfahnen, Hühner, mehr Bewohner
  5. Wasserfall mit Strömung und Gischt am Ende des Sees
  6. Indirektes Licht im Bildraum
  7. Volumenwolken
  8. Lichtstrahlen
  9. Kinobild

## Out of scope
- Förderbänder, Antriebsnetz, Fernbau, Händler, Minispiele, Koop, Gamepad: erst nach dem ersten Spielen

## Build order
1. Rundhütte von der Ernte bis zum letzten Teil
2. Werkplätze und Langhaus
3. Bewohner, Verbesserungen, weitere Epochen
4. Klang, Licht, Feinschliff
