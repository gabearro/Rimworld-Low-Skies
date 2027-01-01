"""Shared hardpoint profiles, direct VF installation and pre-1.5 save compatibility."""
from defs import ET, add, fields, listing, write, mod
# Magazine size, reload in ticks, shots per item, items per shot, CE size and reload.
magazines={
 'Belt':(75,144,4,1,200,468),
 'Hammer':(50,144,2,1,100,468),
 'Lance':(30,210,1,1,50,468),
 'Salvo':(16,732,1,10,12,432),
}
specs=[
 ('Belt','Rill light belt gun','A light belt-fed gun that fits all five helicopters. The gunner fires six rounds per burst. Research the Lantern to unlock it. Without CE, one steel makes four shots.','762x51mmNATO','Bullet_LMG','Shot_AssaultRifle',6.5,31,6,6,34,73,4,80,5,0,0,34500,6,'LS_RotaryFlight'),
 ('Hammer','Rasp heavy gun','A heavy gun that fires three rounds per burst. Research the Gannet to unlock it. It fits every helicopter except the Lantern. Without CE, one steel makes two shots.','50BMG','Bullet_TurretSniper','Shot_Minigun',12,35,3,11,45,103,4,125,9,0,15,43000,7,'LS_Amphibious'),
 ('Lance','Borer 20 mm cannon','A 20 mm cannon that fires two rounds per burst. Research the Shrike to unlock it. Only the Shrike and Kestrel can carry it. Without CE, each shot uses one steel.','20x102mmNATO','Bullet_AutocannonTurret','Shot_Autocannon',27,39,2,14,55,142,7,195,10,2,35,54000,9,'LS_Assault'),
 ('Salvo','Thistle rocket pod','Research Aircraft rockets to fit this pod to a Shrike or Kestrel. Select the pod and pick a target for one unguided shot. Each ready pod can fire once with a paired order. The pilot turns to line up each shot. Keep friendlies clear. Without CE, each rocket uses 10 chemfuel or one high-explosive shell. With CE ammunition enabled, open the reload menu to choose a compatible rocket.','57mmRocket_direct','Bullet_Rocket','RocketswarmLauncher_Fire',30,42,1,1,75,290,13,165,8,2,30,50000,9,'LS_Ordnance')]
def hardpoints(f):
    """Offer one paid upgrade per weapon per compatible hardpoint."""
    legal=[entry for entry in specs if entry[6]<=f['massLimit']]
    assert f['mounts'] in (1,2) and len(legal) in (1,2,4)
    for slot in range(f['mounts']):
        side=['Left','Right'][slot] if f['mounts']==2 else ''
        start='LS_'+f['name']+'_Mount'+str(slot+1)+'_'
        for i,entry in enumerate(legal):
            key,title=entry[:2]
            steel,comp,advanced,plasteel,work,_,tech=entry[-7:]
            # Keep the existing research and the price of a single gun.
            # The VF job is the only transaction. Both wings are independent.
            options=[start+w[0] for w in legal if w[0]!=key]
            pos=(31+6*i-3*(len(legal)-1),6+10*slot if side else 11)
            yield dict(key=start+key,slot=slot,side=side,profile=key,weapon='LS_'+key,
                       label=title+(' ('+side.lower()+')' if side else ''),
                       research=list(dict.fromkeys([f['project'],tech])),replaces=options,
                       mass=entry[6],cost=[steel,comp,advanced,plasteel],parts={},work=work,pos=pos)

def legacy_bill(tree,key,name,inputs,work,skill):
    # Old Bill_Production and unfinished jobs refer to Make_LS_*. Keep the
    # references valid without advertising a recipe on any production bench.
    d=add(tree,'RecipeDef')
    fields(d,defName='Make_LS_'+key,label='finish '+name+' (old bill)',
           description='An existing order from an older colony. Install new weapons directly in Customize on the parked aircraft.',
           jobString='Finishing '+name+'.',workAmount=work,workSpeedStat='GeneralLaborSpeed',
           workSkill='Crafting',effectWorking='Smith',soundWorking='Recipe_Smith')
    add(add(d,'skillRequirements'),'Crafting',skill)
    ingredients=add(d,'ingredients')
    for material,count in inputs.items():
        item=add(ingredients,'li')
        listing(add(item,'filter'),'thingDefs',[material])
        add(item,'count',count)
    listing(add(d,'fixedIngredientFilter'),'thingDefs',inputs)
    add(add(d,'products'),'LS_'+key,1)

def generate():
 tree=ET.Element('Defs')
 legacy=ET.Element('Defs')
 for key,name,desc,caliber,bullet,sound,mass,radius,burst,gap,warm,cool,minimum,steel,components,advanced,plasteel,work,skill,tech in specs:
    d=add(tree,'ThingDef',ParentName='ResourceBase')
    fields(d,defName='LS_'+key,label=name,description=desc+'\\n\\nInstall directly in Customize while parked. A mount gunner operates the weapon. Existing loose weapons can still be fitted from cargo.',
           thingClass='ThingWithComps',stackLimit=1,techLevel='Industrial',soundInteract='Metal_Drop',soundDrop='Standard_Drop')
    fields(add(d,'graphicData'),texPath='LowSkies/Icons/'+key,graphicClass='Graphic_Single',drawSize='(1.15,1.15)')
    listing(d,'thingCategories',['Manufactured'])
    fields(add(d,'statBases'),MaxHitPoints=140+steel,Mass=mass,WorkToMake=work,DeteriorationRate=1,Flammability=.32)
    cost=add(d,'costList');fields(cost,Steel=steel,ComponentIndustrial=components)
    if advanced:add(cost,'ComponentSpacer',advanced)
    if plasteel:add(cost,'Plasteel',plasteel)
    legacy_bill(legacy,key,name,{i.tag:int(i.text) for i in cost},work,skill)
    size,reload,units,cost,ce_size,ce_reload=magazines[key]
    fields(add(add(d,'modExtensions'),'li',Class='LowSkies.AircraftWeapon'),sprite=key,ammoSet='AmmoSet_'+caliber,
        vanillaProjectile=bullet,sound=sound,range=radius,minRange=minimum,burst=burst,interval=gap,warmup=warm,cooldown=cool,
        magazine=size,reloadTicks=reload,shotsPerItem=units,itemsPerShot=cost,ceMagazine=ce_size,ceReloadTicks=ce_reload,
        rocket=str(key=='Salvo').lower())
 write(mod/'1.7/Defs/Weapons.xml',tree)
 write(mod/'1.7/Defs/LegacyBills.xml',legacy)
if __name__=='__main__':generate()
