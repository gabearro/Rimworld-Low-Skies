"""One physical, transportable item per weapon. CE ammo IDs are soft references."""
from defs import ET, add, fields, listing, write, mod
specs=[
 ('Belt','Rill light belt gun','A compact pintle gun for every airframe. The gunner can keep short bursts on a target during a turn.','762x51mmNATO','Bullet_LMG','Shot_AssaultRifle',6.5,31,6,6,34,73,4,80,5,0,0,34500,6,'LS_RotaryFlight'),
 ('Hammer','Rasp heavy gun','A long-recoil heavy gun for the Gannet and larger mounts. Useful against turrets and light armor.','50BMG','Bullet_TurretSniper','Shot_Minigun',12,35,3,11,45,103,4,125,9,0,15,43000,7,'LS_Amphibious'),
 ('Lance','Borer 20 mm cannon','A short aircraft cannon with a two-round burst. Only Shrike and Kestrel cradles can take the recoil.','20x102mmNATO','Bullet_AutocannonTurret','Shot_Autocannon',27,39,2,14,55,142,7,195,10,2,35,54000,9,'LS_Assault'),
 ('Salvo','Thistle rocket pod','Fit under the wing of a Shrike or Kestrel. On a manual order the pilot turns to line up the tube and fires one unguided rocket. Load high-explosive shells as warheads in standard play, or direct-fire 57 mm rockets with Combat Extended ammunition. Keep friendly units clear.','57mmRocket_direct','Bullet_Rocket','RocketswarmLauncher_Fire',30,42,1,1,75,290,13,165,8,2,30,50000,9,'LS_Ordnance')]
def generate():
 tree=ET.Element('Defs')
 for key,name,desc,caliber,bullet,sound,mass,radius,burst,gap,warm,cool,minimum,steel,components,advanced,plasteel,work,skill,tech in specs:
    d=add(tree,'ThingDef',ParentName='ResourceBase')
    fields(d,defName='LS_'+key,label=name,description=desc+'\\n\\nLoad this weapon into the helicopter as cargo. While parked, use Fit weapons to secure it. A mount gunner operates the weapon in local flight.',
           thingClass='ThingWithComps',stackLimit=1,techLevel='Industrial',soundInteract='Metal_Drop',soundDrop='Standard_Drop')
    fields(add(d,'graphicData'),texPath='LowSkies/Icons/'+key,graphicClass='Graphic_Single',drawSize='(1.15,1.15)')
    listing(d,'thingCategories',['Manufactured'])
    fields(add(d,'statBases'),MaxHitPoints=140+steel,Mass=mass,WorkToMake=work,DeteriorationRate=1,Flammability=.32)
    cost=add(d,'costList');fields(cost,Steel=steel,ComponentIndustrial=components)
    if advanced:add(cost,'ComponentSpacer',advanced)
    if plasteel:add(cost,'Plasteel',plasteel)
    recipe=add(d,'recipeMaker')
    fields(recipe,researchPrerequisite=tech,workSpeedStat='GeneralLaborSpeed',workSkill='Crafting',effectWorking='Smith',soundWorking='Recipe_Smith')
    add(add(recipe,'skillRequirements'),'Crafting',skill)
    listing(recipe,'recipeUsers',['FabricationBench' if advanced else 'TableMachining'])
    fields(add(add(d,'modExtensions'),'li',Class='LowSkies.AircraftWeapon'),sprite=key,ammoSet='AmmoSet_'+caliber,
        vanillaProjectile=bullet,sound=sound,range=radius,minRange=minimum,burst=burst,interval=gap,warmup=warm,cooldown=cool,
        rocket=str(key=='Salvo').lower())
 write(mod/'1.7/Defs/Weapons.xml',tree)
if __name__=='__main__':generate()
