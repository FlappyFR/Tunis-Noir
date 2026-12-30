"""La liste des modèles 3D à trouver (docs/ASSETS_A_TROUVER.html et .csv). Ligne : nom|recherche en anglais|combien de modèles différents."""
import csv, html, os, urllib.parse
D = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "docs")
L = [
("Végétation", 1, "Partout dans la ville. Nos plantes sont provisoires : c'est le manque le plus visible.", "mediterranean plants pack", """
Palmier dattier|date palm tree|3
Palmier éventail (Washingtonia)|washingtonia palm|2
Bougainvillier grimpant|bougainvillea|3
Ficus taillé de rue|ficus street tree|2
Olivier|olive tree|2
Oranger ou citronnier|orange tree|2
Eucalyptus|eucalyptus tree|1
Laurier-rose|oleander bush|2
Haie taillée|trimmed hedge|2
Figuier de Barbarie|prickly pear cactus|2
Agave ou aloès|agave plant|2
Géranium en pot|geranium pot|2
Mauvaises herbes de trottoir|weeds sidewalk|3
Touffe d'herbe sèche|dry grass clump|2
Jasmin grimpant|jasmine climbing plant|1"""),
("Café et salon de thé", 1, "35 cafés ouverts sur la carte. On a déjà chaises, tables, chicha et plateaux.", "coffee shop interior pack", """
Machine à expresso professionnelle|commercial espresso machine|2
Moulin à café|coffee grinder commercial|1
Percolateur ou samovar à thé|samovar tea urn|1
Étagère à verres|bar glass shelf|1
Verres à thé et tasses|tea glass set|2
Vitrine de comptoir|countertop display case|1
Caisse enregistreuse|cash register|2
Télévision murale|wall mounted tv|1
Ventilateur de plafond|ceiling fan|1
Ventilateur sur pied|pedestal fan|1
Évier inox|stainless steel sink commercial|1
Cendrier|ashtray|1
Jeu de dominos ou de cartes|dominoes game|1
Presse-agrumes professionnel|commercial juicer|1"""),
("Restaurant et poisson grillé", 1, "48 restaurants : c'est le commerce le plus fréquent de la ville.", "restaurant kitchen pack", """
Table dressée|restaurant table setting|2
Chaise de restaurant en bois|wooden restaurant chair|2
Banquette|restaurant booth|1
Assiettes, couverts, carafe|dinnerware set|2
Plat de poisson grillé|grilled fish plate|2
Couscous ou tajine|couscous dish|1
Salade et entrées|salad plate|1
Panier de pain|bread basket|1
Cuisinière professionnelle|commercial gas stove|1
Hotte de cuisine|kitchen exhaust hood|1
Plan de travail inox|stainless steel prep table|1
Grand réfrigérateur inox|commercial refrigerator|1
Grill à charbon|charcoal grill restaurant|1
Casseroles et marmites|cooking pots set|1
Aquarium ou vivier|lobster tank|1
Porte-menu|menu stand restaurant|1
Pupitre d'accueil|host stand restaurant|1"""),
("Restauration rapide", 1, "15 adresses, plus les vendeurs de rue.", "fast food kitchen props", """
Broche à chawarma|shawarma machine|1
Friteuse|deep fryer commercial|1
Plaque de cuisson|commercial griddle|1
Four à pizza|pizza oven|2
Vitrine chauffante|heated food display|1
Bac à ingrédients|sandwich prep table|1
Sandwich, frites, pizza|fast food set|3
Panneau de menu lumineux sans texte|menu board blank|1
Distributeur de sauces et serviettes|condiment dispenser|1
Distributeur de boissons sans marque|soda fountain|1"""),
("Bar", 2, "12 bars et quelques hôtels.", "bar interior pack", """
Comptoir de bar|bar counter|1
Tireuse à bière|beer tap|1
Étagère à bouteilles|liquor shelf|1
Bouteilles sans marque|liquor bottles generic|3
Casier à bouteilles|bottle crate|2
Verres de bar|bar glasses set|1
Fût|beer keg|1
Lampe suspendue|bar pendant light|2"""),
("Pharmacie", 1, "Commerce très reconnaissable. La croix verte existe déjà.", "pharmacy interior", """
Comptoir de pharmacie|pharmacy counter|1
Rayonnage à médicaments|pharmacy shelves|2
Meuble à tiroirs|pharmacy drawer cabinet|1
Boîtes de médicaments sans marque|medicine boxes|3
Flacons et sirops|medicine bottles|2
Présentoir de crèmes|cosmetics display stand|1
Balance pèse-personne|pharmacy scale|1
Réfrigérateur à vaccins|medical refrigerator|1
Tensiomètre|blood pressure monitor|1
Fauteuil roulant|wheelchair|1"""),
("Hôpital, médecin, dentiste", 2, "3 lieux d'hôpital, 4 médecins, 1 dentiste. Utile aussi quand le joueur est blessé.", "hospital props pack", """
Lit d'hôpital|hospital bed|1
Table d'examen|examination table|1
Brancard|stretcher gurney|1
Pied à perfusion|iv stand|1
Moniteur médical|patient monitor|1
Chariot de soins|medical cart|1
Fauteuil de dentiste|dental chair|1
Lampe d'opération|surgical light|1
Paravent médical|medical screen|1
Rangée de sièges d'attente|waiting room chairs|2
Armoire à pharmacie|medical cabinet|1
Banque d'accueil|hospital reception desk|1
Béquilles|crutches|1"""),
("Coiffeur et barbier", 1, "13 salons. L'enseigne de barbier existe déjà.", "barber shop pack", """
Fauteuil de barbier|barber chair|2
Bac à shampoing|salon shampoo chair|1
Poste de coiffure avec miroir|salon mirror station|2
Casque séchoir|hair dryer hood|1
Outils : ciseaux, tondeuse, peignes|barber tools|1
Flacons et sprays|hair product bottles|1
Chariot de coiffeur|salon trolley|1
Canapé d'attente|waiting sofa|1"""),
("Boulangerie, pâtisserie, glacier", 1, "10 adresses. On a la vitrine à gâteaux et l'étal à pain.", "bakery pack", """
Baguettes et pains|bread baguette|3
Pain plat|flatbread|1
Croissants et viennoiseries|croissant pastry|2
Gâteaux orientaux|baklava|2
Gâteau à étages|layer cake|2
Four de boulanger|bakery oven|1
Pétrin|dough mixer commercial|1
Chariot à plaques|bakery rack trolley|1
Bacs à glace|gelato display|1
Cornets et coupes|ice cream cone|2
Machine à glace italienne|soft serve machine|1"""),
("Boucherie et marché couvert", 2, "Le marché du centre et les bouchers.", "butcher shop pack", """
Vitrine réfrigérée|meat display case|1
Carcasse suspendue|hanging meat carcass|2
Pièces de viande et poulets|raw meat|3
Billot|butcher block|1
Trancheuse|meat slicer|1
Couteaux de boucher|butcher knife set|1
Rail à crochets|meat hook rail|1
Fruits et légumes en vrac|vegetables pack|6
Poissons entiers et crevettes|fresh fish|4
Sacs de semoule ou d'épices|burlap sack spices|2
Bocaux d'olives|olive jar|1"""),
("Épicerie, supermarché, magasin", 1, "20 magasins, et presque un hanout par rue.", "supermarket pack", """
Gondole de supermarché|supermarket shelf|2
Caisse avec tapis|supermarket checkout|1
Caddie|shopping cart|1
Panier de courses|shopping basket|1
Boîtes de conserve sans marque|tin cans food|3
Paquets et cartons sans marque|grocery products generic|4
Bouteilles d'eau et de soda sans marque|plastic bottles|3
Bouteille d'huile et bidon|olive oil bottle|2
Plateau d'œufs|egg tray|1
Présentoir de chips et bonbons|snack display rack|2
Congélateur vertical|supermarket freezer|1
Portique ou tourniquet d'entrée|store entrance gate|1"""),
("Vêtements, téléphonie, souvenirs", 2, "7 magasins de vêtements, une boutique de téléphone, et des touristes l'été.", "clothing store pack", """
Portant à vêtements|clothing rack|2
Mannequins homme, femme, enfant|store mannequin|3
Table de vêtements pliés|folded clothes display|2
Chaussures sur étagère|shoe shelf|2
Cabine d'essayage|fitting room|1
Sacs à main|handbag|2
Comptoir vitré|glass display counter|1
Téléphones et coques sans marque|smartphone display|2
Présentoir de lunettes|sunglasses display|1
Présentoir de cartes postales|postcard rack|1
Chéchia, babouches, éventails|moroccan slippers|3
Lampe orientale|moroccan lamp|3
Tapis roulés|rolled carpet|2"""),
("Banque, change et poste", 1, "10 banques, un bureau de change, 2 postes. Prévu pour les braquages.", "bank interior pack", """
Porte de coffre-fort|bank vault door|1
Petit coffre|safe|2
Casiers de coffres|safe deposit boxes|1
Guichet vitré|bank teller counter|1
Poteaux et cordon de file|stanchion rope|1
Compteuse de billets|money counter|1
Liasses et sacs d'argent sans vraie monnaie|money stack|3
Caméra de surveillance|security camera|3
Boîtier d'alarme|alarm siren box|1
Portique détecteur|metal detector gate|1
Boîtes aux lettres et colis|post office parcels|2
Balance postale|postal scale|1"""),
("Police, douane et zone militaire", 1, "2 postes de police, 4 lieux de douane, 1 zone militaire.", "police station pack", """
Comptoir d'accueil|police front desk|1
Cellule avec barreaux|jail cell|1
Bureau et chaise d'interrogatoire|interrogation room|1
Barrière en béton|concrete barrier jersey|1
Herse|spike strip|1
Guérite de garde|guard booth|1
Barbelés en rouleau|razor wire|2
Sacs de sable|sandbags|2
Tour de guet|watchtower|1
Scanner à bagages|baggage scanner|1
Armoire à armes|gun locker|1
Radio de bureau|police radio|1
Menottes|handcuffs|1
Drapeau tunisien sur mât|tunisia flag|1"""),
("Bureaux, mairie, agences", 2, "10 bureaux, la mairie, les agences de voyages et immobilières.", "office furniture pack", """
Bureau|office desk|3
Chaise de bureau|office chair|2
Ordinateur ancien et récent|office computer|2
Imprimante ou photocopieur|office copier|2
Armoire à dossiers|filing cabinet|2
Dossiers et papiers empilés|paper stack folders|2
Téléphone fixe|desk phone|1
Fontaine à eau|water cooler|1
Tableau d'affichage|bulletin board|1
Plante de bureau|office plant|2
Globe ou maquette de bateau|ship model desk|1
Lampe de bureau|desk lamp|1"""),
("École, université, jardin d'enfants", 2, "26 lieux en tout.", "classroom pack", """
Table d'écolier|school desk|2
Chaise d'école|school chair|1
Tableau noir ou blanc|blackboard classroom|2
Casiers|school lockers|1
Bibliothèque et livres|bookshelf books|2
Toboggan|playground slide|1
Balançoire|playground swing|1
Tourniquet ou jeu à ressort|spring rider playground|2
Cage à grimper|playground climber|1
Panier de basket|basketball hoop|1
Cartables|school backpack|2"""),
("Mosquée, église, synagogue", 2, "Des lieux précis et connus, à traiter avec soin.", "mosque interior", """
Coupole de mosquée|mosque dome|1
Minaret carré du Maghreb|moroccan minaret|1
Mihrab|mihrab|1
Minbar|minbar|1
Tapis de prière|prayer rug|2
Grand lustre|mosque chandelier|1
Meuble à chaussures|shoe rack mosque|1
Fontaine d'ablution|ablution fountain|1
Porte de mosquée|moroccan door carved|1
Banc d'église|church pew|1
Autel|church altar|1
Cloche|church bell|1
Vitrail|stained glass window|1
Cierges et chandeliers|candelabra|2"""),
("Hôtel et maison d'hôtes", 3, "3 hôtels et 2 maisons d'hôtes.", "hotel lobby pack", """
Réception|hotel reception desk|1
Chariot à bagages|luggage cart|1
Valises|suitcase|3
Lit double|hotel bed|2
Table de nuit et lampe|nightstand lamp|1
Fauteuil de hall|lobby armchair|2
Transat de piscine|pool lounger|1
Échelle de piscine|pool ladder|1
Tableau à clés|key rack hotel|1"""),
("Sport et stade", 2, "6 salles de sport, un stade, un centre sportif.", "gym equipment pack", """
Tapis de course|treadmill|1
Vélo d'appartement|exercise bike|1
Banc de musculation|weight bench|1
Haltères et support|dumbbell rack|1
Machine à poulies|cable machine gym|1
Sac de frappe|punching bag|1
Ring de boxe|boxing ring|1
But de football|soccer goal|1
Tribune|stadium bleachers|1
Projecteur de stade|stadium floodlight|1
Banc de touche|soccer dugout|1"""),
("Port, gare maritime et pêche", 1, "L'identité de La Goulette. On a quais, filets, bouées et grue simple.", "harbor props pack", """
Barque de pêche en bois (plus tard)|wooden fishing boat|0
Chalutier (plus tard)|fishing trawler|0
Voilier (plus tard)|sailboat|0
Bateau à moteur (plus tard)|motorboat|0
Zodiac (plus tard)|inflatable boat|0
Ferry (plus tard)|ferry ship|0
Cargo (plus tard)|cargo ship|0
Conteneur|shipping container|3
Portique à conteneurs|container crane|1
Chariot élévateur (plus tard)|forklift|0
Chariot de port|harbor cart|1
Passerelle d'embarquement|boarding gangway|1
Remorque à bateau|boat trailer|1
Hélice et moteur hors-bord|outboard motor|2
Citerne ou silo|industrial tank|2"""),
("Gare du TGM", 1, "5 gares et 18 passages à niveau. On a quai, abri, voie et poteaux.", "train station props", """
Rame de train léger (plus tard)|light rail train|0
Guichet de gare|ticket booth|1
Distributeur de billets|ticket machine|1
Tourniquet|turnstile|1
Horloge de quai|station clock|1
Signal ferroviaire|railway signal|1
Aiguillage|railway switch|1
Haut-parleur|station loudspeaker|1
Banc de quai|train station bench|1"""),
("Station-service, garage et lavage", 1, "6 stations, un lavage, des mécaniciens. La pompe et l'auvent existent.", "auto repair garage pack", """
Pont élévateur|car lift|1
Établi avec étau|workbench vise|1
Servante à outils|tool chest|1
Clés et outils|mechanic tools set|3
Compresseur|air compressor|1
Cric|floor jack|1
Moteur sur support|car engine stand|1
Pièces de carrosserie|car parts|3
Pile de batteries|car battery|1
Bidons d'huile sans marque|oil can|2
Gonfleur de pneus|tire inflator|1
Nettoyeur haute pression|pressure washer|1
Rouleaux de lavage|car wash|1
Extincteur|fire extinguisher|2"""),
("Usine, centrale et chantier", 3, "4 usines, 3 lieux de centrale, 3 chantiers.", "industrial props pack", """
Transformateur électrique|electrical substation|1
Pylône|transmission tower|1
Cheminée d'usine|factory chimney|1
Tuyauterie modulaire|industrial pipes modular|1
Cuve|storage tank|1
Vannes et manomètres|industrial valve|2
Groupe électrogène|diesel generator|1
Fûts métalliques|oil drum|2
Antenne-relais|cell tower|1
Grue de chantier|tower crane|1
Pelleteuse (plus tard)|excavator|0
Cabane de chantier|construction trailer|1
Toilettes de chantier|portable toilet|1"""),
("Vie de rue et animaux", 1, "Ce qui rend une rue vivante.", "street props pack", """
Chat de rue|stray cat animated|3
Chien errant|stray dog animated|2
Mouette|seagull animated|1
Pigeon|pigeon animated|1
Scooter|scooter moped|2
Vélo|old bicycle|2
Triporteur|cargo tricycle|1
Linge étendu|clothesline laundry|3
Vélo d'enfant et jouets|kids toys outdoor|3
Débris et papiers au sol|street litter|4
Bouteilles et canettes vides sans marque|empty cans trash|2
Cageots cassés|broken wooden crate|2
Meubles jetés|abandoned furniture|3
Vieux canapé déchiré|torn old sofa|1
Vieux matelas|old mattress|1
Échoppe de cireur ou de cordonnier|shoe shine stand|1"""),
("Plage", 2, "7 plages. On a transats, cabine, douche et chaise de surveillant.", "beach props pack", """
Parasol en paille scanné|straw beach umbrella|2
Serviettes de plage|beach towel|2
Pédalo|pedal boat|1
Planche à voile ou paddle|paddle board|2
Bouée gonflable|inflatable pool ring|2
Glacière|cooler box|1
Seau, pelle, château de sable|sand bucket toys|2
Filet de volley|beach volleyball net|1
Algues échouées|seaweed beach|2
Coquillages et galets|seashells|2
Rochers de digue|breakwater rocks|3"""),
("Fêtes et culture", 3, "Une salle des fêtes et 2 centres culturels.", "wedding event props", """
Chaise de réception|banquet chair|1
Table ronde nappée|banquet table|1
Trône de mariés|wedding throne|1
Scène|stage platform|1
Enceintes et micro|pa speaker microphone|2
Projecteurs de scène|stage light|1
Darbouka, oud, violon|darbuka|3
Piano|upright piano|1
Tableaux sans œuvre protégée|framed painting|2
Vitrine de musée|museum display case|1"""),
]
SITES = (("Sketchfab", "https://sketchfab.com/search?features=downloadable&type=models&q="), ("Fab", "https://www.fab.com/search?q="), ("Unity", "https://assetstore.unity.com/3d?q="))
def lien(q): return " · ".join(f'<a target="_blank" rel="noopener" href="{html.escape(u + urllib.parse.quote(q))}">{n}</a>' for n, u in SITES)
CASE = '<input type="checkbox" id="{}" aria-label="{}">'
lignes, corps, menu, total, objets, prio = [], [], [], 0, 0, {1: 0, 2: 0, 3: 0}
MOT = {1: "d'abord", 2: "ensuite", 3: "si tu as le temps"}
for i, (nom, p, pourquoi, pack, txt) in enumerate(sorted(L, key=lambda x: x[1]), 1):
    its = [x.split("|") for x in txt.strip().split("\n")]; n = sum(int(x[2]) for x in its); total += n; objets += sum(x[2] != "0" for x in its); prio[p] += n; dossier = f"{i:02d}_" + "".join(c for c in __import__("unicodedata").normalize("NFD", nom.split(",")[0].split(" et ")[0]) if c.isascii() and (c.isalnum() or c == " ")).strip().replace(" ", "_")
    rs = []
    for k, (fr, en, c) in enumerate(its, 1):
        code = f"{i:02d}-{k:02d}"; lignes.append([code, nom, MOT[p], fr, en, c, dossier]); rs.append(f'<tr><td>{"" if c == "0" else CASE.format(code, html.escape(fr))}</td><td>{code}</td><td><label for="{code}">{html.escape(fr)}</label></td><td>{c if c != '0' else 'plus tard'}</td><td>{html.escape(en)}</td><td>{lien(en)}</td></tr>')
    menu.append(f'<a href="#s{i}">{i}. {html.escape(nom)}</a>')
    corps.append(f'<section id="s{i}"><h2>{i}. {html.escape(nom)} <small>{n} modèles, {MOT[p]}</small></h2><p>{html.escape(pourquoi)}</p><p class="pack"><b>Cherche d\'abord un pack :</b> {html.escape(pack)} ({lien(pack)})<br><b>Dossier :</b> {dossier}</p><div class="t"><table><tr><th></th><th>N°</th><th>Objet</th><th>Combien</th><th>Mots à chercher</th><th>Liens</th></tr>{"".join(rs)}</table></div></section>')
page = f'''<!doctype html><html lang="fr"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Modèles à trouver</title><style>
body{{font:16px/1.5 system-ui,sans-serif;max-width:1050px;margin:0 auto;padding:24px 16px 80px;background:#faf8f4;color:#24211d}}a{{color:#0b5a94}}h2{{margin:44px 0 4px;font-size:22px}}small{{font-weight:400;font-size:15px;color:#6a6258}}
nav{{columns:3 230px;margin:20px 0}}nav a{{display:block}}.t{{overflow-x:auto}}table{{border-collapse:collapse;width:100%;background:#fff}}td,th{{text-align:left;padding:7px 10px;border-bottom:1px solid #e4ded4}}th{{font-size:14px;color:#6a6258}}input{{width:19px;height:19px}}tr:has(input:checked){{opacity:.45}}
#n{{position:sticky;top:0;background:#24211d;color:#fff;padding:10px 14px;margin:16px 0;z-index:2}}</style>
<h1>Modèles à trouver pour La Goulette</h1><p>{objets} objets, soit {total} modèles si on prend toutes les variantes : {prio[1]} à prendre d'abord, {prio[2]} ensuite, {prio[3]} si tu as le temps. Un seul pack peut remplir une grande partie d'un chapitre.</p>
<h2>Comment choisir</h2><ul><li><b>Format :</b> FBX ou GLB, avec les textures. Évite les fichiers seulement en .max ou .c4d.</li><li><b>Aspect :</b> réaliste, textures PBR en 2K ou plus. Pas de style dessin animé ni « low poly ».</li><li><b>Poids :</b> vise moins de 50 000 triangles par petit objet. Plus lourd reste possible, je peux alléger.</li><li><b>Licence :</b> CC0, CC BY, licence standard de Fab ou de l'Asset Store. Refuse « Editorial », « NonCommercial », « NoDerivatives » et les modèles copiés d'un autre jeu.</li><li><b>Marques :</b> aucun logo ni nom réel, sauf s'il s'efface facilement.</li><li><b>À garder :</b> le lien et la licence de chaque modèle, dans un fichier lien.txt à côté.</li></ul>
<p><b>Où les déposer :</b> Documents\\TunisNoir_Assets, un dossier par chapitre. Laisse les fichiers .zip tels quels. Ne les mets pas dans le dossier du jeu : il part sur GitHub, et la plupart des licences interdisent de redonner les fichiers.</p>
<div id="n" role="status"></div><nav>{"".join(menu)}</nav>{"".join(corps)}
<script>const C=[...document.querySelectorAll("input")],K="tn-assets-";function n(){{document.getElementById("n").textContent=C.filter(c=>c.checked).length+" objets trouvés sur "+C.length}}C.forEach(c=>{{try{{c.checked=localStorage.getItem(K+c.id)==="1"}}catch(e){{}}c.onchange=()=>{{try{{localStorage.setItem(K+c.id,c.checked?"1":"0")}}catch(e){{}}n()}}}});n()</script></html>'''
open(os.path.join(D, "ASSETS_A_TROUVER.html"), "w", encoding="utf-8", newline="\n").write(page)
with open(os.path.join(D, "ASSETS_A_TROUVER.csv"), "w", encoding="utf-8-sig", newline="") as f: w = csv.writer(f); w.writerow(["numero", "chapitre", "quand", "objet", "recherche", "modeles", "dossier"]); w.writerows(lignes)
base = os.path.join(os.path.expanduser("~"), "Documents", "TunisNoir_Assets")
for d in sorted({l[6] for l in lignes}): os.makedirs(os.path.join(base, d), exist_ok=True)
print(objets, total, prio); print([(i, nom) for i, (nom, *_) in enumerate(sorted(L, key=lambda x: x[1]), 1)]); print(os.listdir(base))
