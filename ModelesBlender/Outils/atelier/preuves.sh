T=/c/Users/alike/AppData/Local/Temp/claude/s/432029106130/scratchpad
L="GARAGE:GARAGE_Front_BlueShutter_SH280x270 DET:DET_AC_Split_Large TERR:TERR_Set_StrawSky_4 FENCE:FENCE_Gate_DoubleCircles_GD300x200 RAIL:RAIL_Hearts_Seg050 STREET:STREET_Lamp_CastIron_3 SHUT:SHUT_PersienneFlap_WM120x130 WIN:WIN_TallWhite_WM120x130 ROOF:ROOF_Parapet_MerlonsFrieze_Stepped_W100 RAIL:RAIL_Grille_Window_Curved_WM120x130 FACADE:FACADE_Band_Cornice_Modillions_W300 BALC:BALC_Corbels_W300_D100 DOOR:DOOR_ArchedBlue_D2150x240 SIGN:SIGN_LightBox_W260 SHOP:SHOP_Stall_Fruit PORT:PORT_Gear_Anchor LAND:LAND_Monument_AnchorFountain LIFE:LIFE_WashBasin SITE:SITE_ConcreteMixer RUIN:RUIN_CollapsedSlab"
unset SORTIE
for x in $L; do
 case $x in SHUT*) ;; *) bash $T/ph1.sh 50cm,3m,15m,gris,fil,sans 900 40 $x;; esac
 bash $T/ph1.sh usure 600 28 $x
done
