import bpy, math, os, sys, random
from mathutils import Vector
from math import sin, cos, pi
import numpy as np
OUT = sys.argv[sys.argv.index('--')+1]
os.makedirs(OUT,exist_ok=True)
bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(use_global=False)
bpy.context.scene.unit_settings.system='METRIC'
def mat(name, color, metallic=0, rough=.35):
    m=bpy.data.materials.new(name);m.diffuse_color=(*color,1);m.use_nodes=True
    p=m.node_tree.nodes.get('Principled BSDF');p.inputs['Base Color'].default_value=(*color,1);p.inputs['Metallic'].default_value=metallic;p.inputs['Roughness'].default_value=rough
    return m
M={
 'CastIron':mat('CastIron',(.055,.058,.06),.5,.48),
 'Copper':mat('Copper',(.55,.25,.125),.83,.32),
 'BrushedSteel':mat('BrushedSteel',(.58,.61,.62),.82,.31),
 'DarkSteel':mat('DarkSteel',(.11,.12,.13),.8,.34),
 'Walnut':mat('Walnut',(.22,.105,.052),0,.46),
 'Porcelain':mat('Porcelain',(.86,.88,.83),0,.18),
 'RimAccent':mat('RimAccent',(.28,.34,.34),.27,.23),
 'SaltCeramic':mat('SaltCeramic',(.83,.82,.71),0,.31),
 'PepperCeramic':mat('PepperCeramic',(.18,.21,.21),0,.30),
 'OilGlass':mat('OilGlass',(.31,.38,.07),.13,.19),
 'WaterGlass':mat('WaterGlass',(.18,.47,.54),.12,.19),
 'PaperLabel':mat('PaperLabel',(.84,.80,.62),0,.62),
 'CapDark':mat('CapDark',(.12,.13,.115),.15,.42),
 'Holes':mat('Holes',(.025,.027,.025),0,.75)
}
def assign(obj, name):
    obj.data.materials.append(M[name]); return obj
def bevel(o, width=.025, segments=3):
    md=o.modifiers.new('Soft manufactured edge','BEVEL');md.width=width;md.segments=segments
    md=o.modifiers.new('Weighted normals','WEIGHTED_NORMAL');md.keep_sharp=True
def cube(name,loc,dimensions,material,bevel_width=.025):
    bpy.ops.mesh.primitive_cube_add(size=1,location=loc);o=bpy.context.object;o.name=name;o.dimensions=dimensions
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    if bevel_width: bevel(o,bevel_width,4)
    assign(o,material);return o
def sphere(name,loc,r,material,scale=(1,1,1)):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=16,ring_count=8,radius=r,location=loc);o=bpy.context.object;o.name=name;o.scale=scale
    assign(o,material)
    for p in o.data.polygons:p.use_smooth=True
    return o
def lathe(name, profile, materials, n=96):
    # Ordered continuous cross-section; material on segment ending at each ring.
    verts=[];faces=[]; mids=[]; uv=[]
    for r,z,m in profile:
        for i in range(n):
            a=2*pi*i/n;verts.append((r*cos(a),r*sin(a),z))
    for j in range(len(profile)-1):
        for i in range(n):
            k=(i+1)%n;faces.append((j*n+i,(j+1)*n+i,(j+1)*n+k,j*n+k))
            mids.append(materials.index(profile[j+1][2]))
    mesh=bpy.data.meshes.new(name+'Mesh');mesh.from_pydata(verts,[],faces);mesh.update()
    o=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(o)
    for m in materials:mesh.materials.append(M[m])
    layer=mesh.uv_layers.new(name='SurfaceUV')
    for p,idx in zip(mesh.polygons,mids):
        p.material_index=idx;p.use_smooth=True
        for li in p.loop_indices:
            v=mesh.vertices[mesh.loops[li].vertex_index].co
            layer.data[li].uv=(v.x+.5,v.y+.5)
    return o
def profile_vessel(name,height,outer,inside,rim):
    return lathe(name,[
      (.001,0,inside),(.40,0,inside),(.445,.003,inside),
      (.465,.017,inside),(.482,height*.72,inside),(.486,height-.009,inside),
      (.49,height,rim),(.503,height+.002,rim),(.514,height-.005,rim),
      (.518,height-.015,outer),(.51,height*.72,outer),(.492,-.027,outer),
      (.465,-.049,outer),(.40,-.054,outer),(.001,-.054,outer)
    ], list(dict.fromkeys([inside,rim,outer])))
def tube(name, points, thick, material):
    curve=bpy.data.curves.new(name,'CURVE');curve.dimensions='3D';curve.resolution_u=12;curve.bevel_depth=thick;curve.bevel_resolution=4
    sp=curve.splines.new('BEZIER');sp.bezier_points.add(len(points)-1)
    for b,p in zip(sp.bezier_points,points):b.co=p;b.handle_left_type='AUTO';b.handle_right_type='AUTO'
    ob=bpy.data.objects.new(name,curve);bpy.context.collection.objects.link(ob);ob.data.materials.append(M[material])
    for selected in bpy.context.selected_objects:selected.select_set(False)
    bpy.context.view_layer.objects.active=ob;ob.select_set(True);bpy.ops.object.convert(target='MESH');ob.select_set(False)
    return ob
def export(name, fn):
    before=set(bpy.data.objects)
    fn()
    objects=[o for o in bpy.data.objects if o not in before]
    for o in bpy.context.selected_objects:o.select_set(False)
    for o in objects:o.select_set(True)
    bpy.context.view_layer.objects.active=objects[0]
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT,name+'.fbx'),use_selection=True,
        axis_forward='-Z',axis_up='Y',apply_unit_scale=True,add_leaf_bones=False,mesh_smooth_type='FACE',bake_anim=False)
    col=bpy.data.collections.new(name);bpy.context.scene.collection.children.link(col)
    for o in objects:
        for old in list(o.users_collection):old.objects.unlink(o)
        col.objects.link(o)
    return objects
def skillet():
    profile_vessel('Forged copper skillet',.075,'Copper','CastIron','BrushedSteel')
    cube('Riveted handle bracket',(.525,0,.045),(.17,.14,.07),'BrushedSteel',.018)
    cube('Walnut grip',(.82,0,.075),(.48,.13,.105),'Walnut',.04)
    cube('Steel grip end', (1.055,0,.075),(.06,.13,.105),'BrushedSteel',.02)
    for y in [-.065,.065]:sphere('Solid rivet',(.47,y,.044),.022,'BrushedSteel',(.45,1,1))
def deep_vessel(name, height, outer, inside):
    profile_vessel(name,height,outer,inside,'BrushedSteel')
    for side in [-1,1]:
        tube('Loop handle',[(side*.51,-.115,height*.72),(side*.63,-.13,height*.79),(side*.70,0,height*.85),(side*.63,.13,height*.79),(side*.51,.115,height*.72)],.025,'DarkSteel')
        for y in [-.115,.115]:sphere('Handle rivet',(side*.51,y,height*.72),.023,'BrushedSteel')
    # Rolled base collar.
    lathe('Bottom collar',[(.47,-.047,'DarkSteel'),(.48,-.035,'DarkSteel'),(.484,-.017,'BrushedSteel')],['DarkSteel','BrushedSteel'])
def plate():
    lathe('Porcelain dinner plate',[(.001,0,'Porcelain'),(.31,0,'Porcelain'),(.36,.003,'Porcelain'),(.40,.017,'Porcelain'),(.465,.037,'Porcelain'),(.486,.04,'RimAccent'),(.50,.034,'Porcelain'),(.495,.018,'Porcelain'),(.40,-.012,'Porcelain'),(.26,-.026,'Porcelain'),(.23,-.035,'Porcelain'),(.18,-.035,'Porcelain'),(.001,-.023,'Porcelain')],['Porcelain','RimAccent'])
def shaker(kind):
    ceramic='SaltCeramic' if kind=='Salt' else 'PepperCeramic'
    lathe(kind+' mill',[(.001,-.49,ceramic),(.34,-.49,ceramic),(.41,-.46,ceramic),(.45,-.36,ceramic),(.46,.20,ceramic),(.41,.30,ceramic),(.43,.32,'BrushedSteel'),(.48,.36,'BrushedSteel'),(.48,.43,'BrushedSteel'),(.42,.49,'BrushedSteel'),(.001,.49,'BrushedSteel')],[ceramic,'BrushedSteel'])
    lathe('Accent collar',[(.45,.25,'DarkSteel'),(.46,.26,'DarkSteel'),(.44,.29,'DarkSteel')],['DarkSteel'])
    for j in range(9):
        a=j*2*pi/8; radius=0 if j==8 else .22
        sphere('Fine shaker aperture',(radius*cos(a),radius*sin(a),.4905),.034,'Holes',(1,1,.075))
def bottle(kind):
    glass='OilGlass' if kind=='Oil' else 'WaterGlass'
    lathe(kind+' cruet',[(.001,-.49,glass),(.38,-.49,glass),(.46,-.44,glass),(.47,-.35,glass),(.47,.19,glass),(.44,.24,glass),(.25,.33,glass),(.18,.38,glass),(.18,.42,glass),(.24,.43,'CapDark'),(.24,.48,'CapDark'),(.19,.50,'BrushedSteel'),(.001,.50,'BrushedSteel')],[glass,'CapDark','BrushedSteel'])
    lathe('Cream paper label',[(.471,-.25,'PaperLabel'),(.473,-.23,'PaperLabel'),(.473,.10,'PaperLabel'),(.471,.12,'PaperLabel')],['PaperLabel'])
    lathe('Colored label stripe',[(.474,-.14,glass),(.474,-.09,glass)], [glass])
def knife():
    cube('Blade',(-.18,0,.01),(.65,.12,.015),'BrushedSteel',.008)
    cube('Bolster',(.17,0,.025),(.09,.13,.045),'BrushedSteel',.012)
    cube('Wooden handle',(.37,0,.026),(.32,.115,.055),'Walnut',.02)
    for x in [.25,.38,.49]:sphere('Rivet',(x,0,.055),.013,'BrushedSteel', (1,1,.25))
def spoon():
    sphere('Spoon bowl',(-.23,0,.016),.16,'BrushedSteel',(1.18,.66,.13))
    cube('Spoon stem',(.13,0,.022),(.48,.05,.024),'BrushedSteel',.015)
    cube('Rounded spoon grip',(.38,0,.025),(.21,.065,.028),'BrushedSteel',.012)
groups=[]
for name,fn in [('Skillet',skillet),('Fryer',lambda:deep_vessel('Deep fryer',.45,'DarkSteel','CastIron')),('Stockpot',lambda:deep_vessel('Stockpot',.40,'BrushedSteel','BrushedSteel')),('Plate',plate),('Salt',lambda:shaker('Salt')),('Pepper',lambda:shaker('Pepper')),('OilBottle',lambda:bottle('Oil')),('WaterBottle',lambda:bottle('Water')),('Knife',knife),('Spoon',spoon)]:
    groups.append((name,export(name,fn)))
# Save a laid-out Blender source gallery; FBX files above retain original pivots.
for i,(name,obs) in enumerate(groups):
    off=Vector(((i%4)*2.65,(i//4)*2.0,0))
    for o in obs:o.location+=off
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT,'Cooker_Workstation_Props.blend'),compress=True)
# Tileable high-frequency PBR-style grayscale surface masks.
N=256
rng=np.random.default_rng(20270102)
y,x=np.mgrid[0:N,0:N].astype(float)/N
def field(freqx,freqy):
    phase=rng.uniform(0,2*pi,6)
    return sum(np.sin(2*pi*(x*freqx*(i+1)+y*freqy*((i%3)+1))+phase[i])/(i+1) for i in range(6))
fine=rng.random((N,N)); broad=field(3,5); detail=field(17,11)
fibers=field(27,3);marble=np.exp(-np.abs(np.sin(2*pi*(4*x+1.6*y+.07*field(4,3))))*11)
meat=np.clip(.76+.085*broad+.065*fibers+.04*detail+.12*marble+.05*fine,.48,1)
potato=np.clip(.78+.09*broad+.08*detail+.065*fine,.55,1)
butter=np.clip(.93+.025*detail+.018*fine,.82,1)
steel=np.clip(.76+.09*np.sin(y*2*pi*90+.3*field(2,3))+.06*fine,.56,1)
iron=np.clip(.65+.12*detail+.15*fine,.40,1)
wood=np.clip(.72+.13*field(2,18)+.05*fine,.4,1)
def write_png(name,a):
    a=np.clip(a,0,1).astype(np.float32)
    rgb=np.zeros((N,N,4),dtype=np.float32);rgb[:,:,:3]=a[:,:,None];rgb[:,:,3]=1
    im=bpy.data.images.new(name,width=N,height=N,alpha=False); im.colorspace_settings.name='Non-Color'
    im.pixels.foreach_set(rgb.ravel());im.filepath_raw=os.path.join(OUT,name+'.png');im.file_format='PNG';im.save();bpy.data.images.remove(im)
for name,a in [('MeatGrain',meat),('PotatoGrain',potato),('ButterGrain',butter),('BrushedMetal',steel),('IronGrain',iron),('WoodGrain',wood)]:write_png(name,a)
# Tangent-space detail maps, generated from the same material height signals.
def normal_png(name,a,strength):
    dx=(np.roll(a,-1,1)-np.roll(a,1,1))*strength;dy=(np.roll(a,-1,0)-np.roll(a,1,0))*strength
    norm=np.sqrt(dx*dx+dy*dy+1)
    rgb=np.stack([.5-.5*dx/norm,.5-.5*dy/norm,.5+.5/norm,np.ones_like(a)],axis=-1).astype(np.float32)
    im=bpy.data.images.new(name,width=N,height=N,alpha=False);im.colorspace_settings.name='Non-Color'
    im.pixels.foreach_set(rgb.ravel());im.filepath_raw=os.path.join(OUT,name+'.png');im.file_format='PNG';im.save();bpy.data.images.remove(im)
normal_png('MeatNormal',meat,1.3);normal_png('PotatoNormal',potato,1.1);normal_png('MetalNormal',steel,.7);normal_png('IronNormal',iron,1.2)
print('COOKER_ART_DONE',os.listdir(OUT))

