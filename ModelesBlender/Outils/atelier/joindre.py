import json,sys,csv,collections,math,re
import xml.etree.ElementTree as ET
D="C:/Users/alike/Documents/GitHub/Tunis-Noir/docs/Cartes/"
P=json.load(open(sys.argv[1]+"/places.json",encoding="utf8"))
B=list(csv.DictReader(open(D+"LIEUX_PAR_BATIMENT.csv",encoding="utf-8-sig")))
lat0=36.8177;kx=111320*math.cos(math.radians(lat0));ky=110990
XY=lambda la,lo:(lo*kx,la*ky)
nd,poly={},{}
ids={b["batiment"] for b in B}
for f in ("nord_est","nord_ouest","sud_est","sud_ouest"):
    r=ET.parse(D+f"osm/{f}.osm").getroot()
    for n in r.iter("node"): nd[n.get("id")]=XY(float(n.get("lat")),float(n.get("lon")))
    for w in r.iter("way"):
        if w.get("id") in ids: poly[w.get("id")]=[q.get("ref") for q in w.findall("nd")]
poly={k:[nd[i] for i in v if i in nd] for k,v in poly.items()}
print("batiments",len(B),"avec contour",len(poly))
def dist(p,q):
    x,y=p;d=False;m=1e9
    for (a,b),(c,e) in zip(q,q[1:]):
        if (b>y)!=(e>y) and x<(c-a)*(y-b)/(e-b)+a: d=not d
        L=(c-a)**2+(e-b)**2;t=0 if L==0 else max(0,min(1,((x-a)*(c-a)+(y-b)*(e-b))/L))
        m=min(m,math.hypot(x-a-t*(c-a),y-b-t*(e-b)))
    return 0.0 if d else m
MOTS=[(r"parapharmac|paraland","magasin"),(r"pharmac|صيدلية","pharmacie"),(r"patiss|pâtiss|حلويات","pâtisserie"),(r"boulang|baguette","boulangerie"),(r"auto.?[ée]cole","bureau"),(r"garderie|jardin d.enfant|cr[eè]che|روضة|حضانة|maternelle","jardin d'enfants"),
 (r"salle des f[eê]tes","salle des fêtes"),(r"\bbank\b|\buib\b|\bbiat\b|\bbna\b|\bstb\b","banque"),(r"lav.?auto|lavage auto","lavage auto"),(r"eco.?lav|pressing|laverie","laverie"),(r"boucherie","boucherie"),(r"superette","épicerie"),(r"monoprix|carrefour","supermarché"),
 (r"tabac|taba","tabac"),(r"^(caf[eé]|salon de th|مقهى)","café"),(r"^mosqu|^جامع","mosquée"),(r"cabinet d.?r|cabinet doc|^dr ","médecin"),(r"voyage|travel|tours?\b","agence de voyages"),(r"immo","agence immobilière"),(r"traiteur","restaurant"),(r"coiff|hamdi","coiffeur")]
T={}
for g,l in {"restaurant":"restaurant seafood_restaurant french_restaurant african_restaurant italian_restaurant mediterranean_restaurant barbecue_restaurant diner mexican_restaurant korean_restaurant tapas_bar molecular_gastronomy_restaurant delicatessen caterer food_and_drink","restauration rapide":"fast_food_restaurant pizza_restaurant burger_restaurant sandwich_shop doner_kebab_restaurant pancake_house fish_and_chips_restaurant","café":"cafe coffee_shop tea_room smoothie_juice_bar","bar":"bar pub lounge wine_bar cocktail_bar brewery","glacier":"ice_cream_shop frozen_yogurt_shop","coiffeur":"beauty_salon hair_salon","vêtements":"clothing_store childrens_clothing_store womens_clothing_store shoe_store fashion_boutique fashion_and_apparel_store second_hand_store fashion_accessories_store","magasin":"eyewear_store optometry bookstore pet_store electronics_store furniture_store beauty_supply_store computer_store hunting_and_fishing_store shopping linen_store jewelry_store newspaper_and_magazines_store liquor_store custom_clothing_store sporting_goods_store arts_crafts_and_hobby_store vitamin_and_supplement_store audio_visual_equipment_store medical_supply_store computer_hardware_company","quincaillerie":"hardware_store hardware_home_and_garden_store","téléphonie":"mobile_phone_store","agence immobilière":"real_estate_agent real_estate_service","agence de voyages":"travel_service tour_operator travel_company travel_agent","boulangerie":"bakery","pâtisserie":"dessert_shop cupcake_shop","épicerie":"grocery_store","supermarché":"superstore","boucherie":"butcher_shop","banque":"bank_or_credit_union","bureau de change":"currency_exchange","pharmacie":"pharmacy","dentiste":"dental_clinic orthodontics","médecin":"health_care doctors_office physical_therapy outpatient_care_facility osteopathic_medicine massage_therapy","hôpital":"hospital","école":"school elementary_school private_school middle_school high_school language_school","jardin d'enfants":"preschool day_care_preschool","université":"college_university campus_building","salle de sport":"gym gymnastics_center sport_or_fitness_facility","garage automobile":"automotive_repair","lavage auto":"car_wash","vente de voitures":"auto_dealer","station-service":"gas_station","hôtel":"hotel","administration":"government_office","mairie":"town_hall","bureau":"insurance_agency financial_service attorney_or_law_firm corporate_or_business_office printing_service employment_agency freight_and_cargo_service driving_school car_rental_service","marché":"farmers_market","église":"christian_place_of_worship roman_catholic_place_of_worship","mosquée":"muslim_place_of_worship","centre culturel":"cultural_center art_gallery"}.items():
    for t in l.split(): T[t]=g
FAUX=re.compile(r"port de tunis|^no name|bateau|ميناء|musik|en ligne|online|make.?up|berges|sidi bou|ariana|monstir|monastir|steg|digital|consult|à louer|academy",re.I)
def genre(p):
    n=p["names"]["primary"]; t=(p["taxonomy"] or {}).get("primary")
    if FAUX.search(n): return None
    for r,g in MOTS:
        if re.search(r,n,re.I) : return g
    return T.get(t)
k=collections.Counter((round(p["lat"],4),round(p["lon"],4)) for p in P)
E=collections.Counter(); L=[]; vus=set()
for p in sorted(P,key=lambda p:-p["confidence"]):
    if p["confidence"]<0.4: E["peu sûr"]+=1; continue
    if k[(round(p["lat"],4),round(p["lon"],4))]>7: E["position par défaut"]+=1; continue
    g=genre(p)
    if not g: E["pas un commerce ou genre flou"]+=1; continue
    c=re.sub(r"\W","",p["names"]["primary"].lower())[:14]
    if (c,g) in vus: E["doublon"]+=1; continue
    vus.add((c,g)); q=XY(p["lat"],p["lon"]); m=(1e9,None)
    for b in B:
        x=XY(float(b["latitude"]),float(b["longitude"]))
        if abs(x[0]-q[0])>160 or abs(x[1]-q[1])>160 or b["forme"] in("annexe","abri"): continue
        z=poly.get(b["batiment"]); d=dist(q,z) if z and len(z)>3 else max(0,math.hypot(x[0]-q[0],x[1]-q[1])-6)
        if d<m[0]: m=(d,b)
    if m[0]>25: E["hors de La Goulette ou loin de tout bâtiment"]+=1; continue
    L.append((g,p,m[0],m[1]))
print(E); print("gardés",len(L),collections.Counter("dedans" if d==0 else "<8" if d<8 else "<15" if d<15 else "<25" for _,_,d,_ in L))
FAM={"restaurant":"r","restauration rapide":"r","café":"c","bar":"c","glacier":"c"}
R=[]
for g,p,d,b in L:
    dit=b["lieux"].split(" + ") if b["lieux"] else []
    if b["certitude"]!="supposé" and any(x==g or FAM.get(x,x)==FAM.get(g,g) for x in dit): e="déjà connu"
    elif b["certitude"]=="supposé": e="remplace un supposé"
    else: e="ajoute à un connu"
    R.append((e,g,p,d,b))
print(collections.Counter(r[0] for r in R)); S={r[4]["batiment"] for r in R if r[0]=="remplace un supposé"}
print("bâtiments supposés résolus",len(S),collections.Counter(next(b["c_est"] for b in B if b["batiment"]==s) for s in S).most_common(12))
print(collections.Counter(r[1] for r in R).most_common()); print(collections.Counter(r[4]["quartier"] for r in R))
w=csv.writer(open(sys.argv[1]+"/../lieux_scr/joints.csv","w",newline="",encoding="utf8")); w.writerow("batiment genre distance confiance etat source latitude longitude".split())
for e,g,p,d,b in sorted(R,key=lambda r:(r[4]["quartier"],r[4]["adresse"])): w.writerow([b["batiment"],g,round(d,1),round(p["confidence"],2),e,p["sources"][0]["dataset"],f'{p["lat"]:.6f}',f'{p["lon"]:.6f}'])
