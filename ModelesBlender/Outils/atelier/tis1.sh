cd "/c/Users/alike/Documents/GitHub/Tunis-Noir/ModelesBlender/Outils"
bash /c/Users/alike/AppData/Local/Temp/claude/s/432029106130/scratchpad/fam.sh ROOF RAIL AWN
"/c/Program Files/Blender Foundation/Blender 5.3/5.3/python/bin/python.exe" -X utf8 tissus_composer.py
"/c/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b --factory-startup -P soleil_derriere.py -- C:/Users/alike/AppData/Local/Temp/claude/s/432029106130/scratchpad/tissus 640 ROOF:ROOF_Life_Laundry_Sheets_W300 ROOF:ROOF_Life_Laundry_Clothes_W300 RAIL:RAIL_Cover_Tarp_W200 AWN:AWN_Basket_W160 TERR:TERR_Parasol_Round DET:DET_DoorCurtain TERR:TERR_Parasol_Square DET:DET_Awning_ShopFabric 2>&1 | grep "SOLEIL\|Error"
