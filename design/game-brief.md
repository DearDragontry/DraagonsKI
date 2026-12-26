# Game Brief: Thatchfolk

> Bis 25.12.2026 hieß das Spiel „How they build the Villages“. Der neue Name steht für die Leute unter dem Reetdach (thatch, folk); im Steam-Shop gab es am 25.12.2026 keinen Treffer dafür. Das ist keine Markenrecherche.

## In your words
Das Spiel soll How they build the Villages heißen. Recherchiere bitte genau darüber wie die menschen früher primitiv dörfer gbaut haben und setzte es spielerisch in loe poly grafik um. baue spielmechaniken von how they build the pyramids ein. das man den fortschritt merkt.

**Pitch:** Du baust mit Steinbeil, Lehm und Schilf ein Steinzeitdorf Teil für Teil auf, vom Jägerlager über das Dorf mit Palisade bis zum Fachwerkhaus, und jedes fertige Haus bringt neue Bewohner, die mitbauen.

**Genre:** First-Person-Aufbauspiel mit Automatisierung

**Controls:** WASD, Maus, Leertaste · LMB halten: ernten, ablegen, nehmen, setzen · RMB halten: am Werkplatz mithelfen · Q: Last auf den Boden werfen · M: Karte · Tab: Dorf (Verbesserungen, Aufgaben) · Esc: Menü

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
- Bauplatz und Gebäude frei wählen (Baufenster, Vorschau, Drehen, Abreißen)
- Rohstoff ernten, am Werkplatz verarbeiten (20 s, Mithelfen beschleunigt), tragen, setzen
- Jedes Teil bringt Muscheln, Meilensteine bringen mehr
- Muscheln kaufen Verbesserungen; fertige Häuser bringen Bewohner, die ganze Arbeitsketten übernehmen
- Bewohner äußern Wünsche; wer sie erfüllt, bekommt Muscheln, Freundschaft und schnellere Arbeit
- Eine fertige Epoche schaltet die nächste mit größeren Häusern und neuen Techniken frei

## Goal & fail state
- Ziel: die Vorgaben aller 13 Epochen erreichen, vom Lager bis zur Freien Stadt. Danach frei weiterbauen, bis 300 Bauten und 120 Bewohner.
- Kein endgültiges Verlieren; Ohnmacht kostet nur die getragene Last.

## Epochen und Quellen
| Epoche | Bauten | Beleg |
|---|---|---|
| Lager, um 7800 v. Chr. | 2 Rundhütten: Stangen, Schilf | Howick: Birkenstangen-Gerüst, Dach wohl Rasensoden, evtl. mit Reet [1] |
| Erste Bauern, um 5500 | Langhaus, Backofen | 5 Pfostenreihen, davon 3 tragend innen [2]; Reihenfolge Gerüst, Reetdach, Flechtwand, Lehm [3] |
| Dorf, um 5200 | 2 Langhäuser, Brunnen | Eichenbohlen, Fälldaten 5206 bis 5098 v. Chr. [4] |
| Geschütztes Dorf, um 5000 | Großes Langhaus, Palisade | Häuser bis 45 m; einzelne Dörfer zeitweise mit Palisade und Graben [5] |
| Handwerkerdorf, um 4900 | Getreidespeicher, Tiergehege, Werkstatt mit Brennofen, Versammlungshaus | Goseck: Kreis aus Palisaden, etwa 4900 bis 4600 v. Chr., mit Rinderschädeln und Hornzapfen [7]; Speicher mit erhöhtem Boden auf gekerbten Steinen in Dhra', Jordanien [8] |
| Dorf am See, um 3900 | 3 Pfahlhäuser, Bootssteg mit Einbaum, Räucherhütte | Bodensee, ab 3919 v. Chr. [12]; Einbäume als erstes Verkehrsmittel [13]; Räuchern in Fischerhütten am Zugersee nur vermutet [14] |
| Bronzezeit, um 1500 | 2 Wohnstallhäuser, Bronzegießerei, Grabhügel | Vieh unter dem Dach nach 1500 v. Chr. [15]; Werkstätten sind selten belegt, die Form ist frei [16]; Hügel mit Steinkranz, etwa 1600 bis 1200 v. Chr. [17] |
| Keltendorf, um 600 | 2 Blockhäuser, Schmiede, Pfostenspeicher, Lehmziegelmauer | Heuneburg: Pfosten-, Block- und Schwellenbauten, Speicher auf Stelzen, verputzte Lehmziegelmauer [18]; Eisen bei Neuenbürg ab dem 7. oder 6. Jh. v. Chr. [19] |
| Römerzeit, um 150 n. Chr. | 2 Streifenhäuser, Gutshof, Badehaus, Wachturm | Streifenhaus als typisches Haus im Lagerdorf [20]; Gutshof mit Säulengang, Ecktürmen, Glasfenstern und Bodenheizung [21]; Türme am Limes [22] |
| Dorf unter der Burg, um 1050 n. Chr. | Turmhügelburg, Holzkirche, 2 Webhütten | Motten im 11. und 12. Jh. [23]; Holzkirchen in Bayern bis weit ins 11. Jh. [24]; Grubenhäuser zum Weben [25] |
| Fachwerkhaus, um 1300 n. Chr. | Fachwerkhaus nach Adrians Vorlage | Heugasse 3 in Esslingen, 1261/62 datiert [9]; Dachziegel im 13. Jh. zuerst in Städten, spätestens ab dem 15. Jh. gegen Brände vorgeschrieben [10] |
| Marktstadt, um 1400 n. Chr. | 5 Fachwerkhäuser, Markthalle, Wassermühle am Fluss, Aussichtsturm | Domesday Book 1086: rund 6000 Mühlen in England [11]; Turm frei erfunden |
| Freie Stadt, um 1500 n. Chr. | Rathaus, Steinkirche, Druckerei, Windmühle, Marktbrunnen | Rathaus Michelstadt, 1484 [26]; Windmühlen ab den 1180ern [27]; Buchdruck ab etwa 1450 [28]; Marktbrunnen Hildesheim, 1402 genannt [29] |

Weitere Fakten im Spiel: Eiche mit Steinbeil in etwa 20 Minuten gefällt [6]; Lehm mit Sand und Häcksel [3]; Lehmgruben direkt neben dem Haus [5]; Spondylus-Muscheln vom Mittelmeer wurden weit getauscht [5].

Bewusst vereinfacht: Die Zeiten sind stark gerafft, die Häuser kürzer, ein Teil steht für viele, und dass Muscheln Geld waren, ist nicht belegt. Der Lehmofen ist typisch jungsteinzeitlich, seine Form hier ist frei gestaltet. Zwischen den Epochen springt das Spiel um Jahrhunderte, die Bauten stammen aus verschiedenen Gegenden. Der Rundspeicher kommt aus dem Nahen Osten und ist dort viel älter. Ahnensteine, geschnitzte Säulen und Wandmuster sind erfunden, ebenso der gemauerte Schornstein und die Glasfenster an einem Haus auf dem Land um 1300: Sie folgen der Bildvorlage.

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
11. https://en.wikipedia.org/wiki/Watermill
12. https://pfahlbauten.denkmalpflege-bw.de/en/general-information/discover-explore-and-conserve
13. https://whc.unesco.org/uploads/nominations/1363.pdf
14. https://www.researchgate.net/publication/318421632_Ein_jungsteinzeitlicher_Einbaum_aus_dem_Zugersee
15. https://scholarlypublications.universiteitleiden.nl/access/item:2716880/view
16. https://www.landesmuseum-vorgeschichte.de/en/nebra-sky-disc/from-copper-ore-to-celestial-image
17. https://www.museum-vilsbiburg.de/wp-content/uploads/2022/02/4b-Treidlkofen-Geschichte_compressed-1.pdf
18. https://www.kavalierstour.de/heuneburg
19. https://ahnp.ub.uni-heidelberg.de/journals/nbdpfbw/article/download/11882/5739
20. http://www.limesstrasse.de/en/deutsche-limes-strasse/about-us/the-history-of-the-limes
21. http://www.novaesium.de/villae.htm
22. https://www.worldhistory.org/article/1810/a-visitors-guide-to-romes-frontier-in-germany
23. https://www.regionalgeschichte.net/bibliothek/glossar/begriffe/eintrag/motte.html
24. http://mikulcice.arub.cz/wp-content/uploads/2016/06/ITM-8_16_Codreanu_web.pdf
25. https://stadtgeschichtebasel.ch/index/geschichten/2019-2022/01/fruehe_burgen.html
26. https://www.michelstadt.de/sehenswertes-altstadt/historisches-rathaus-id_59
27. https://millsarchive.org/2016/09/06/from-quern-to-computer-the-history-of-flour-milling/7
28. https://www.historisches-lexikon-bayerns.de/Lexikon/Buchdruck_(15./16._Jahrhundert)
29. https://digital.ub.uni-paderborn.de/download/pdf/8228625.pdf

## Regeln der Steam-Fassung

**Bauen.** Ein Gebäude darf stehen, wo der Boden eben und trocken ist und nichts anderes steht (`Village.Refuses`). Brücken müssen Wasser queren, die Mühle muss den Fluss erreichen, Palisaden rasten aneinander ein (`Village.Snap`). Häuser, in denen jemand wohnt, bleiben stehen; wer sonst abreißt, gibt die Muscheln zurück. Welche Bauten eine Epoche verlangt, steht in `Plans.Goals`. Das Mausrad dreht in Schritten von 5 Grad, mit Umschalt von 1 Grad, R um 45 Grad.

**Formeln** (Werte in `balance.json`, beide wachsen in gleichen Schritten, damit man das nächste Ziel im Kopf ausrechnen kann):
- Erfahrung bis zur nächsten Kraftstufe = `xpBase + xpStep × Stufe` (72 + 36 × Stufe)
- Muscheln für Meilenstein n (ab 0) = `milestoneBase + milestoneStep × n` (15 + 8 × n)
- Kosten eines Teils = `partCost` Stück der passenden Ware (2). Ein Langhaus mit 115 Teilen braucht also 230 Waren
- Muscheln je fertige Epoche = gesetzte Teile × `epochRewardShare` (0,5)
- Bewohner je Haus (`Plans`): Rundhütte 1, Langhaus 3, 4 und 6, Fachwerkhaus 3, Pfahlhaus 3, Wohnstallhaus, Blockhaus und Streifenhaus 4, Gutshof 6. Mit den doppelten Kosten dauert ein Durchgang nach Überschlag etwa dreimal so lange wie vorher

**Wünsche** (`Folk.Think`): bauen, etwas bringen, eine Aufgabe, eine Pause, Gesellschaft am Feuer, ein Ausflug. Ein Wunsch folgt immer aus der Lage: was dem Dorf fehlt, was die Person den ganzen Tag tut, die Tageszeit. Höchstens 5 zugleich, nach 7 Minuten verfällt er. Erfüllt: Stimmung +0,25, 15 Muscheln, Freundschaft mit genau diesem Spieler. Verfallen: Stimmung −0,12. Tempo = 0,85 + 0,3 × Stimmung.

**Bauern und Brot** (`Core/Farm.cs`, `Crop` und `Bakery` in `Use.cs`). Auf fertigen Feldern reift Weizen in `fieldSeconds` (180 s) und gibt `fieldGrain` (8) Getreide, danach wächst er neu. Bauern (sechste Aufgabe) und Spieler ernten ihn und bringen ihn zum Ofen, der bis zu `ovenGrain` (16) fasst. Je `loafGrain` (2) Getreide werden in `bakeSeconds` (15 s) ein Brot im Vorrat, mit einer fertigen Mühle `millBread` (2). Jeder isst alle `mealSeconds` (480 s) ein Brot, wird davon um `moodMeal` (0,04) zufriedener und arbeitet um `fedPace` (25 %) schneller. Niemand verhungert, ohne Brot ist alles wie vorher. Ein Feld ernährt so 10 bis 11 Bewohner, mit Mühle doppelt so viele (8 ÷ 2 ÷ 180 × 480).

**Metall** (`Item.Ore`, `Item.Metal`, `Land.Stations[4]`). Ab der Bronzezeit liegt Erz am Seeufer, der Schmelzofen macht Metall daraus. Bewohner übernehmen die Kette als siebte Aufgabe. Eine fertige Bronzegießerei und eine fertige Schmiede machen alle beim Ernten um je `metalPace` (15 %) schneller.

**Bauten mit Nutzen seit dem Dorf am See.** Räucherhütte: eine Mahlzeit hält `smokedMeal` (1,5) mal so lange. Badehaus: eine Mahlzeit hebt die Stimmung `bathMood` (2) mal so stark. Windmühle: so viel mehr Brot wie die Wassermühle, beide zählen zusammen. Auf Aussichtsturm, Wachturm, Burgturm und Pfahlhaus kann man hinaufsteigen.

**Häuser ausbauen** (`Plans.Loft`, `Village.NextLoft`, `Village.Extend`). Jede Rundhütte, jedes Langhaus und jedes Fachwerkhaus bekommt ab Epoche 2 nacheinander zwei Dachkammern mit Gaube, im Langhaus auch mit Zwischenboden und Leiter. Sie kosten `loftShells` (40, dann 80) Muscheln und je nach Haus 8 bis 16 Teile, gebaut wird wie bei jedem Bau, auch von den Bewohnern. In jede zieht ein Bewohner ein. Eine Dachkammer ist im Code ein eigener Bau am selben Platz (`Plan.on`), sie zählt nicht als Haus für die Ziele einer Epoche und lässt sich nicht abreißen.

**Wege** (`Plans.Way`, `Paths`, `Village.RoadPace`). Flache Steine oder Bohlen (Pfosten), je Stück 3 m und zwei Teile. Die Stücke rasten Ende an Ende ein, dürfen sich kreuzen und durch das Tor führen. Darauf gehen Spieler und Bewohner um `roadPace` (35 %) schneller. In der Wegsuche kostet ein Meter Weg drei Viertel eines Meters Wiese, deshalb nehmen Bewohner ihn genau dann, wenn er Zeit spart. Auf kurzen Strecken unter 10 m gehen sie geradeaus.

**Wildtiere** (`Wild.cs`, Werte unter `beasts` in `balance.json`). 116 Tiere in 28 Gruppen: Hirsche, Hasen, Füchse, Wildschweine, Enten, Krähen, Finken. Fluchtabstand = `flee` × (0,45 bei stillem bis 1,25 bei rennendem Spieler) × (1 − 0,65 × Vertrauen). Vertrauen wächst, solange jemand ruhig zwischen `flee` und `alert` bleibt, voll nach `shy` Sekunden. Flieht eines, flieht die Gruppe. Nachts ziehen sie näher zum Dorf, Enten und Füchse kommen neugierig zu dem, der lange stillsteht. Ein zutrauliches Tier (Vertrauen ab 0,85) lässt sich streicheln und bleibt danach 45 Sekunden bei diesem Spieler. Der Dorfhund (`flee` 0) wohnt im Dorf, kommt auf Winken aus bis zu 45 m angelaufen, begleitet Spieler eine Weile und setzt sich, wo er stehen bleibt. In See, Teich und Fluss springt ab und zu ein Fisch (`Fish.cs`).

**Plausch.** Alle 14 bis 34 Sekunden bleiben zwei Bewohner ohne Aufgabe in der Nähe eines Spielers stehen und wechseln zwei Sätze (`Talk.Gossip`): über Regen, Eule, Ziegen oder über das, was der Spieler gebaut hat.

**Last am Boden** (`Heap` in `Op.cs`, `HeapView` in `Use.cs`, `maxHeaps`, `heapNear`). Taste Q wirft die ganze Last einen Schritt nach vorn. Sie bleibt dort liegen, auch im Spielstand, bis ein Spieler sie wieder aufnimmt, so viel er tragen kann. Würfe innerhalb von 1,2 m werden ein Haufen. Bewohner rühren die Haufen nicht an.

**Tasten in der Anzeige** (`Options.Hint`, `Hud.Hint`). Alles, was man tun kann, steht mit seiner Taste davor, immer nach der eigenen Belegung: im Blick auf das Ding in der Mitte, was immer geht unten links, das Ablegen neben der Last.

**Stock werfen** (`Stick.cs`, `throwFar`). Taste T wirft einen Stock in Blickrichtung, bis 14 m, nur auf offenen Boden. Der Dorfhund holt ihn aus bis zu 45 m Entfernung und legt ihn vor die Füße dessen, der geworfen hat.

**Kinder** (`Kids.cs`, `kidsPer`, `kidsMost`, `kidRun`, `tagReach`). Auf vier Bewohner kommt ein Kind, höchstens sechs. Sie spielen tagsüber Fangen und ruhen dazwischen aus, nachts und bei Regen sind sie im Haus. Jeder Spieler kann mitspielen: ein Kind ansprechen, dann muss man selbst fangen und wird danach auch gefangen. Wer sich über 30 m von allen Kindern entfernt, ist wieder draußen. Es gibt dafür keine Muscheln, es ist nur Spiel.

**Abend am Feuer** (`Villager.Dance`, `Game.Feast`). Von der Dämmerung bis tief in den Abend spielt einer der Sitzenden Flöte, bis zu acht ohne Aufgabe tanzen im Kreis um die Bänke. Die Musik kommt vom Feuer und wird mit der Entfernung leiser. Winkt ein Spieler am Feuer, stehen auch die anderen auf und tanzen mit.

**Regen** (`Rain.cs`, `rainPause` und `rainSeconds` in `balance.json`). Etwa alle zehn Minuten ein Schauer von rund 100 Sekunden, für alle Spieler zugleich. Himmel, Licht und Sicht werden trüb, der Boden dunkel, auf blanker Erde stehen Pfützen. Unter Dächern bleibt es trocken; Bewohner ohne Aufgabe laufen in das nächste Haus. Danach steht bei tiefer Sonne ein Regenbogen am Himmel. Der Regen ändert keine Regel und keinen Wert.

**Mehrere Spieler.** Jede Änderung am Dorf ist ein `Op`. Der Gastgeber prüft und wendet sie an und schickt sie weiter, dieselben Ops ergeben überall dasselbe Dorf. Kraft und Last gehören jedem Spieler selbst, Muscheln und Verbesserungen allen. Bis zu vier spielen zusammen (`Core/Party.cs`), über Steam (Freunde-Lobby und Valves Relay, `Game/Steam.cs`) oder per Adresse im Heimnetz (`Core/Link.cs`, Port 27418). Das Dorf liegt beim Gastgeber, ein Gast bekommt den Spielstand und danach jede Änderung. Orte von Spielern, Bewohnern und Tieren gehen zehnmal je Sekunde herum. Weicht die Prüfzahl `Village.Sum` ab, holt sich der Gast das Dorf neu. Solange Freunde da sind, hält kein Menü die Zeit an. Jeder Spieler trägt eine eigene Farbe. Mit F winkt man, Bewohner in 14 m Nähe winken zurück. Auf den Stämmen am Feuer und auf Bänken kann man sitzen, wo gerade niemand sitzt; andere sehen das.

## Features
- [x] Freies Bauen mit 26 Bauten in fünf Gruppen, Fluss, Bach, See, Teich und Wald
- [x] Bewohner mit Namen, Stimmung und Wünschen, die jeden Spieler einzeln kennen
- [x] Wald mit bemoosten Stämmen, Pilzen und Wildtieren, die jeden Spieler einzeln bemerken
- [x] Zusammen spielen: 1 bis 4 Spieler, über Steam oder per Adresse
- [x] Ernten, Verarbeiten, Tragen, Setzen mit sichtbarem Bauplan
- [x] 13 Epochen; Stein, Dachziegel und Metall als neue Waren. Ältere Spielstände laden weiter
- [x] Muscheln, Meilensteine, sieben Verbesserungen, Kraft steigt durch Arbeit
- [x] Bewohner mit Aufgaben
- [x] Wege aus Stein und Bohlen, auf denen alle schneller sind
- [x] Häuser mit zwei Dachkammern ausbauen
- [x] Bauern, Felder, Ofen und Mühle: Brot macht schneller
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
- Förderbänder, Antriebsnetz, Fernbau, Händler, Minispiele, Gamepad: erst nach dem ersten Spielen

## Build order
1. Rundhütte von der Ernte bis zum letzten Teil
2. Werkplätze und Langhaus
3. Bewohner, Verbesserungen, weitere Epochen
4. Klang, Licht, Feinschliff
