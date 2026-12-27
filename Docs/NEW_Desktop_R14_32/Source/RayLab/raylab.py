"""NEW R14.32. Standalone Vulkan 1.2 inline hardware ray query on R10Kit.
Run on x64 Windows with the supplied HLSL, DXC, original R10Kit.bytes,
numpy and vulkan 1.3.275.1. No Vulkan surface, editor or game is created.
"""
import argparse, csv, hashlib, json, struct, time, zlib
from pathlib import Path
import numpy as np
from vulkan import *
from compile_ray import compile_shader
from contextlib import ExitStack

def check(condition,message):
    if not condition: raise RuntimeError(message)

def SHA(b): return hashlib.sha256(b).hexdigest()

def geometry(path):
    data=path.read_bytes()
    nv,ni=struct.unpack_from('<II',data)
    check(3<=nv<=65535 and 3<=ni<=400000 and ni%3==0,'R10Kit header')
    raw=np.frombuffer(data,'<f4',nv*7,8).reshape(nv,7)
    pos=raw[:,:3].copy()
    idx=np.frombuffer(data,'<u4',ni,8+nv*28).reshape(-1,3)
    check(idx.max()<nv and np.isfinite(pos).all(),'R10Kit bounds')
    print('812 xyz extents',pos.min(0),pos.max(0))
    check(pos[:,0].max()<8,'Calibration triangle overlaps vehicle')
    pos=np.vstack([pos,np.array([[9,-1,4],[11,-1,4],[10,1,4]],'<f4')])
    idx=np.vstack([idx,np.array([[nv,nv+1,nv+2]],'<u4')])
    return pos,idx,SHA(data)

def pmap(device,name):
    address=lib.vkGetDeviceProcAddr(device,name.encode())
    check(address!=ffi.NULL,'Unresolved '+name)
    return ffi.cast('PFN_'+name,address)

W,H=640,360
# Vulkan core 1.2 flags. The Python loader leaves these aliases at None.
ADDRESS=0x00020000
ALLOCATE_ADDRESS=0x00000002
def run(stack,spv,verts,indices):
    cleanup=stack.callback
    a=VkApplicationInfo(pApplicationName='R172 independent ray query',apiVersion=VK_MAKE_VERSION(1,2,0))
    ins=vkCreateInstance(VkInstanceCreateInfo(pApplicationInfo=a),None)
    cleanup(vkDestroyInstance,ins,None)
    gpu=next(d for d in vkEnumeratePhysicalDevices(ins) if vkGetPhysicalDeviceProperties(d).vendorID==0x10de and 'RTX' in vkGetPhysicalDeviceProperties(d).deviceName)
    prop=vkGetPhysicalDeviceProperties(gpu)
    print(prop.deviceName,'driver',prop.driverVersion)
    check(prop.apiVersion>=VK_MAKE_VERSION(1,2,0),'Vulkan 1.2 required')
    exts=['VK_KHR_acceleration_structure','VK_KHR_ray_query','VK_KHR_deferred_host_operations']
    check(set(exts)<={e.extensionName for e in vkEnumerateDeviceExtensionProperties(gpu,None)},'Missing extensions')
    ray=VkPhysicalDeviceRayQueryFeaturesKHR()
    acc=VkPhysicalDeviceAccelerationStructureFeaturesKHR(pNext=ray)
    ad=VkPhysicalDeviceBufferDeviceAddressFeatures(pNext=acc)
    vkGetPhysicalDeviceFeatures2(gpu,VkPhysicalDeviceFeatures2(pNext=ad))
    check(ray.rayQuery and acc.accelerationStructure and ad.bufferDeviceAddress,'Missing features')
    extra=VkPhysicalDeviceAccelerationStructurePropertiesKHR()
    vkGetPhysicalDeviceProperties2(gpu,VkPhysicalDeviceProperties2(pNext=extra))
    alignment=extra.minAccelerationStructureScratchOffsetAlignment
    check(alignment>0,'No scratch alignment reported')
    families=vkGetPhysicalDeviceQueueFamilyProperties(gpu)
    family=next(i for i,p in enumerate(families) if p.queueFlags & VK_QUEUE_COMPUTE_BIT and p.timestampValidBits>0)
    tmask=(1<<families[family].timestampValidBits)-1
    qci=VkDeviceQueueCreateInfo(queueFamilyIndex=family,queueCount=1,pQueuePriorities=[1.0])
    ray=VkPhysicalDeviceRayQueryFeaturesKHR(rayQuery=1)
    acc=VkPhysicalDeviceAccelerationStructureFeaturesKHR(pNext=ray,accelerationStructure=1)
    ad=VkPhysicalDeviceBufferDeviceAddressFeatures(pNext=acc,bufferDeviceAddress=1)
    dev=vkCreateDevice(gpu,VkDeviceCreateInfo(pNext=ad,queueCreateInfoCount=1,pQueueCreateInfos=[qci],enabledExtensionCount=len(exts),ppEnabledExtensionNames=exts),None)
    cleanup(vkDestroyDevice,dev,None)
    queue=vkGetDeviceQueue(dev,family,0)
    memTypes=vkGetPhysicalDeviceMemoryProperties(gpu)
    api={k:pmap(dev,'vk'+k) for k in ('CreateAccelerationStructureKHR','GetAccelerationStructureBuildSizesKHR','GetAccelerationStructureDeviceAddressKHR','CmdBuildAccelerationStructuresKHR','DestroyAccelerationStructureKHR','GetBufferDeviceAddress')}
    def buffer(size,usage,initial=None,host=False,addr=True):
        access=VK_MEMORY_PROPERTY_DEVICE_LOCAL_BIT
        if initial is not None or host: access=VK_MEMORY_PROPERTY_HOST_VISIBLE_BIT|VK_MEMORY_PROPERTY_HOST_COHERENT_BIT
        buf=vkCreateBuffer(dev,VkBufferCreateInfo(size=size,usage=usage|(ADDRESS if addr else 0),sharingMode=VK_SHARING_MODE_EXCLUSIVE),None)
        req=vkGetBufferMemoryRequirements(dev,buf)
        ix=next(i for i in range(memTypes.memoryTypeCount) if req.memoryTypeBits&(1<<i) and memTypes.memoryTypes[i].propertyFlags&access==access)
        flags=VkMemoryAllocateFlagsInfo(flags=ALLOCATE_ADDRESS) if addr else None
        mem=vkAllocateMemory(dev,VkMemoryAllocateInfo(pNext=flags,allocationSize=req.size,memoryTypeIndex=ix),None)
        cleanup(vkFreeMemory,dev,mem,None);cleanup(vkDestroyBuffer,dev,buf,None)
        vkBindBufferMemory(dev,buf,mem,0)
        if initial is not None:
            check(len(initial)==size,'Input size')
            span=vkMapMemory(dev,mem,0,size,0);span[:]=initial;vkUnmapMemory(dev,mem)
        base=0
        if addr:
            info=VkBufferDeviceAddressInfo(buffer=buf)
            base=api['GetBufferDeviceAddress'](dev,ffi.addressof(info))
            check(base!=0,'No device address')
        return buf,mem,base
    pool=vkCreateCommandPool(dev,VkCommandPoolCreateInfo(queueFamilyIndex=family),None);cleanup(vkDestroyCommandPool,dev,pool,None)
    cb=vkAllocateCommandBuffers(dev,VkCommandBufferAllocateInfo(commandPool=pool,level=VK_COMMAND_BUFFER_LEVEL_PRIMARY,commandBufferCount=1))[0]
    vkBeginCommandBuffer(cb,VkCommandBufferBeginInfo(flags=VK_COMMAND_BUFFER_USAGE_ONE_TIME_SUBMIT_BIT))
    def barrier(src,dst,reads,writes):
        b=VkMemoryBarrier(srcAccessMask=reads,dstAccessMask=writes)
        vkCmdPipelineBarrier(cb,src,dst,0,1,[b],0,None,0,None)
    build=VK_PIPELINE_STAGE_ACCELERATION_STRUCTURE_BUILD_BIT_KHR
    def make(level,geo,primitives):
        info=VkAccelerationStructureBuildGeometryInfoKHR(type=level,flags=VK_BUILD_ACCELERATION_STRUCTURE_PREFER_FAST_TRACE_BIT_KHR,mode=VK_BUILD_ACCELERATION_STRUCTURE_MODE_BUILD_KHR,geometryCount=1,pGeometries=[geo])
        sizes=VkAccelerationStructureBuildSizesInfoKHR()
        api['GetAccelerationStructureBuildSizesKHR'](dev,VK_ACCELERATION_STRUCTURE_BUILD_TYPE_DEVICE_KHR,ffi.addressof(info),ffi.new('uint32_t*',primitives),ffi.addressof(sizes))
        check(sizes.accelerationStructureSize and sizes.buildScratchSize,'Missing AS size')
        buf,_,_=buffer(sizes.accelerationStructureSize,VK_BUFFER_USAGE_ACCELERATION_STRUCTURE_STORAGE_BIT_KHR)
        ci=VkAccelerationStructureCreateInfoKHR(buffer=buf,size=sizes.accelerationStructureSize,type=level)
        out=ffi.new('VkAccelerationStructureKHR*')
        check(api['CreateAccelerationStructureKHR'](dev,ffi.addressof(ci),ffi.NULL,out)==0,'AS allocation failed')
        obj=out[0];cleanup(api['DestroyAccelerationStructureKHR'],dev,obj,ffi.NULL)
        ai=VkAccelerationStructureDeviceAddressInfoKHR(accelerationStructure=obj)
        address=api['GetAccelerationStructureDeviceAddressKHR'](dev,ffi.addressof(ai))
        check(address!=0,'Missing AS address')
        _,_,tmp=buffer(sizes.buildScratchSize+alignment,VK_BUFFER_USAGE_STORAGE_BUFFER_BIT)
        info.dstAccelerationStructure=obj
        info.scratchData.deviceAddress=((tmp+alignment-1)//alignment)*alignment
        ranges=VkAccelerationStructureBuildRangeInfoKHR(primitiveCount=primitives)
        ptr=ffi.new('VkAccelerationStructureBuildRangeInfoKHR**',ffi.addressof(ranges))
        api['CmdBuildAccelerationStructuresKHR'](cb,1,ffi.addressof(info),ptr)
        barrier(build,build|VK_PIPELINE_STAGE_COMPUTE_SHADER_BIT,VK_ACCESS_ACCELERATION_STRUCTURE_WRITE_BIT_KHR,VK_ACCESS_ACCELERATION_STRUCTURE_READ_BIT_KHR)
        return obj,address,sizes.accelerationStructureSize
    def inputBuffer(data):
        return VkDeviceOrHostAddressConstKHR(deviceAddress=buffer(len(data),VK_BUFFER_USAGE_ACCELERATION_STRUCTURE_BUILD_INPUT_READ_ONLY_BIT_KHR,data)[2])
    tri=VkAccelerationStructureGeometryTrianglesDataKHR(vertexFormat=VK_FORMAT_R32G32B32_SFLOAT,vertexData=inputBuffer(verts.tobytes()),vertexStride=12,maxVertex=len(verts)-1,indexType=VK_INDEX_TYPE_UINT32,indexData=inputBuffer(indices.tobytes()))
    geom=VkAccelerationStructureGeometryKHR(geometryType=VK_GEOMETRY_TYPE_TRIANGLES_KHR,geometry=VkAccelerationStructureGeometryDataKHR(triangles=tri),flags=VK_GEOMETRY_OPAQUE_BIT_KHR)
    _,address,blasBytes=make(VK_ACCELERATION_STRUCTURE_TYPE_BOTTOM_LEVEL_KHR,geom,len(indices))
    identity=struct.pack('<12fIIQ',1,0,0,0,0,1,0,0,0,0,1,0,0xff000000,0,address)
    instances=VkAccelerationStructureGeometryInstancesDataKHR(data=inputBuffer(identity))
    geom=VkAccelerationStructureGeometryKHR(geometryType=VK_GEOMETRY_TYPE_INSTANCES_KHR,geometry=VkAccelerationStructureGeometryDataKHR(instances=instances))
    tlas,_,tlasBytes=make(VK_ACCELERATION_STRUCTURE_TYPE_TOP_LEVEL_KHR,geom,1)
    print('BLAS/TLAS bytes',blasBytes,tlasBytes)
    stage=VK_SHADER_STAGE_COMPUTE_BIT
    types=(VK_DESCRIPTOR_TYPE_ACCELERATION_STRUCTURE_KHR,VK_DESCRIPTOR_TYPE_STORAGE_BUFFER)
    bindings=[VkDescriptorSetLayoutBinding(binding=i,descriptorType=t,descriptorCount=1,stageFlags=stage) for i,t in enumerate(types)]
    setlayout=vkCreateDescriptorSetLayout(dev,VkDescriptorSetLayoutCreateInfo(pBindings=bindings),None)
    cleanup(vkDestroyDescriptorSetLayout,dev,setlayout,None)
    layout=vkCreatePipelineLayout(dev,VkPipelineLayoutCreateInfo(pSetLayouts=[setlayout]),None)
    cleanup(vkDestroyPipelineLayout,dev,layout,None)
    module=vkCreateShaderModule(dev,VkShaderModuleCreateInfo(codeSize=len(spv),pCode=spv),None)
    cleanup(vkDestroyShaderModule,dev,module,None)
    info=VkComputePipelineCreateInfo(layout=layout,stage=VkPipelineShaderStageCreateInfo(stage=stage,module=module,pName='main'))
    pipeline=vkCreateComputePipelines(dev,VK_NULL_HANDLE,1,[info],None)[0]
    cleanup(vkDestroyPipeline,dev,pipeline,None)
    sizes=[VkDescriptorPoolSize(type=t,descriptorCount=1) for t in types]
    dsp=vkCreateDescriptorPool(dev,VkDescriptorPoolCreateInfo(maxSets=1,pPoolSizes=sizes),None)
    cleanup(vkDestroyDescriptorPool,dev,dsp,None)
    ds=vkAllocateDescriptorSets(dev,VkDescriptorSetAllocateInfo(descriptorPool=dsp,pSetLayouts=[setlayout]))[0]
    nbytes=16*W*H
    outbuf,mem,_=buffer(nbytes,VK_BUFFER_USAGE_STORAGE_BUFFER_BIT,host=True,addr=False)
    asi=VkWriteDescriptorSetAccelerationStructureKHR(pAccelerationStructures=[tlas])
    output=VkDescriptorBufferInfo(buffer=outbuf,offset=0,range=nbytes)
    records=[VkWriteDescriptorSet(pNext=asi,dstSet=ds,dstBinding=0,descriptorCount=1,descriptorType=types[0]),VkWriteDescriptorSet(dstSet=ds,dstBinding=1,descriptorCount=1,descriptorType=types[1],pBufferInfo=[output])]
    vkUpdateDescriptorSets(dev,2,records,0,None)
    vkCmdBindPipeline(cb,VK_PIPELINE_BIND_POINT_COMPUTE,pipeline)
    vkCmdBindDescriptorSets(cb,VK_PIPELINE_BIND_POINT_COMPUTE,layout,0,1,[ds],0,None)
    count=13
    timer=vkCreateQueryPool(dev,VkQueryPoolCreateInfo(queryType=VK_QUERY_TYPE_TIMESTAMP,queryCount=count*2),None)
    cleanup(vkDestroyQueryPool,dev,timer,None)
    vkCmdResetQueryPool(cb,timer,0,count*2)
    compute=VK_PIPELINE_STAGE_COMPUTE_SHADER_BIT
    for i in range(count):
        vkCmdWriteTimestamp(cb,compute,timer,2*i)
        vkCmdDispatch(cb,W//8,H//8,1)
        vkCmdWriteTimestamp(cb,compute,timer,2*i+1)
        if i!=count-1:barrier(compute,compute,VK_ACCESS_SHADER_WRITE_BIT,VK_ACCESS_SHADER_WRITE_BIT)
    barrier(compute,VK_PIPELINE_STAGE_HOST_BIT,VK_ACCESS_SHADER_WRITE_BIT,VK_ACCESS_HOST_READ_BIT)
    vkEndCommandBuffer(cb)
    f=vkCreateFence(dev,VkFenceCreateInfo(),None)
    cleanup(vkDestroyFence,dev,f,None)
    cleanup(vkDeviceWaitIdle,dev)
    submit=VkSubmitInfo(pCommandBuffers=[cb])
    t0=time.perf_counter()
    vkQueueSubmit(queue,1,[submit],f)
    vkWaitForFences(dev,1,[f],VK_TRUE,20_000_000_000)
    print('Aggregate wall ms incl. builds and fence',round(1000*(time.perf_counter()-t0),3))
    raw=bytes(vkMapMemory(dev,mem,0,nbytes,0));vkUnmapMemory(dev,mem)
    stamp=ffi.new('uint64_t[]',2*count)
    vkGetQueryPoolResults(dev,timer,0,2*count,16*count,stamp,8,VK_QUERY_RESULT_64_BIT|VK_QUERY_RESULT_WAIT_BIT)
    period=float(prop.limits.timestampPeriod)
    ms=[((stamp[2*i+1]-stamp[2*i])&tmask)*period/1e6 for i in range(count)]
    check(min(ms)>0,'Invalid timestamps')
    print('Calibration',np.frombuffer(raw,dtype='<u4',count=12).reshape(-1,4))
    version=int(prop.apiVersion)
    return raw,dict(device=str(prop.deviceName),driver_version_raw=int(prop.driverVersion),vulkan='%d.%d.%d'%(version>>22,version>>12&1023,version&4095),extensions=exts,BLAS_bytes=blasBytes,TLAS_bytes=tlasBytes,timestamp_ns=period,dispatch_ms=ms)
def unit(v):
    return v/np.linalg.norm(v,axis=-1,keepdims=True)

def verify(raw,verts,idx):
    check(len(raw)==W*H*16,'Readback length mismatch')
    u=np.frombuffer(raw,'<u4').reshape(-1,4)
    f=u.view('<f4')
    check(u[0,0]==len(idx)-1 and np.allclose(f[0,1:],[4,.25,.5],atol=1e-5),'Control centre failed')
    check(np.all(u[1:3,0]==0xffffffff) and not u[1:3,1:].any(),'Control misses failed')
    eye=np.array([4.15,1.87,5.35])
    front=unit(np.array([0,.45,0])-eye)
    right=unit(np.cross(front,np.array([0,1,0])))
    up=np.cross(right,front)
    j=np.arange(W*H)
    rays=unit(front+.34*((j%W+.5-320)[:,None]*right-(j//W+.5-180)[:,None]*up)/180)
    hit=(j>=3)&(u[:,0]!=0xffffffff)
    check(8000<hit.sum()<W*H-1000,'Unexpected coverage')
    check(u[hit,0].max()<len(idx)-1,'Invalid body index')
    tri=verts[idx[u[hit,0]]].astype('f8')
    t=f[hit,1]
    xy=f[hit,2:4].astype('f8')
    check(np.all(np.isfinite(xy)) and xy.min()>-2e-5 and xy.sum(1).max()<=1.00002,'Barycentric bounds')
    check(np.all((t>.001)&(t<=30)),'Range check')
    pos=tri[:,0]+(tri[:,1]-tri[:,0])*xy[:,0,None]+(tri[:,2]-tri[:,0])*xy[:,1,None]
    residual=np.linalg.norm(eye+t[:,None]*rays[hit]-pos,axis=1)
    check(residual.max()<.0001,'GPU triangle and ray do not meet')
    # Independent double-precision Moller-Trumbore for 24 hits and 24 misses.
    # All body triangles participate. Compare distances rather than primitive
    # IDs, which can differ at the exact shared edge of two triangles.
    a,b,c=verts[idx[:-1]].astype('f8').transpose(1,0,2)
    e1=b-a;e2=c-a;delta=eye-a;cross=np.cross(delta,e1)
    dot=lambda a,b:np.einsum('...i,...i->...',a,b)
    numer=dot(e2,cross)
    peak=0.0;probes=[]
    for mask in [hit,(j>=3)&~hit]:
        pool=np.flatnonzero(mask)
        for k in pool[np.linspace(0,len(pool)-1,26,dtype=int)[1:-1]]:
            axis=rays[k]
            h=np.cross(axis,e2)
            den=dot(e1,h)
            inv=np.divide(1,den,out=np.zeros_like(den),where=np.abs(den)>1e-12)
            x=dot(delta,h)*inv;y=dot(cross,axis)*inv
            dist=numer*inv
            valid=(x>=0)&(y>=0)&(x+y<=1)&(dist>.001)&(dist<=30)
            check(bool(valid.any())==bool(hit[k]),'CPU hit classification at '+str(k))
            cpu=dist[valid].min() if valid.any() else 0.
            peak=max(peak,abs(cpu-f[k,1]))
            probes.append([int(k%W),int(k//W),int(hit[k]),float(f[k,1]),float(cpu)])
    check(peak<.001,'CPU closest hit disagrees with GPU')
    return dict(width=W,height=H,body_hits=int(hit.sum()),body_misses=int(W*H-3-hit.sum()),distinct_triangles=int(len(np.unique(u[hit,0]))),control_index=int(u[0,0]),control_t=float(f[0,1]),control_bary=f[0,2:].tolist(),control_misses=2,max_reprojection_mm=float(1000*residual.max()),cpu_checked=len(probes),max_cpu_t_error_mm=float(1000*peak)),probes

def plot(raw,verts,idx):
    # Diagnostic colour ramp along intersection depth. Unhit pixels stay dark.
    # No raster renderer, reference photo or visual assets are inputs.
    u=np.frombuffer(raw,'<u4').reshape(-1,4)
    hit=(u[:,0]!=0xffffffff)&(np.arange(len(u))>=3)
    t=u.view('<f4')[hit,1]
    z=np.clip((t-t.min())/(t.max()-t.min()),0,1)
    rgb=np.zeros((len(u),3),'u1')
    rgb[:]=[9,16,27]
    palette=np.array([[255,218,137],[250,119,67],[185,54,70],[101,66,160],[61,146,201],[127,231,221]])
    rgb[hit]=np.stack([np.interp(z,np.linspace(0,1,len(p)),p) for p in palette.T],axis=1).astype('u1')
    def chunk(k,data):
        return struct.pack('>I',len(data))+k+data+struct.pack('>I',zlib.crc32(k+data))
    data=b''.join(bytes([0])+row.tobytes() for row in rgb.reshape(H,W,3))
    return bytes.fromhex('89504e470d0a1a0a')+chunk(b'IHDR',struct.pack('>IIBBBBB',W,H,8,2,0,0,0))+chunk(b'IDAT',zlib.compress(data,9))+chunk(b'IEND',b'')

def main():
    import gzip
    cmd=argparse.ArgumentParser(description=__doc__)
    cmd.add_argument('body',type=Path)
    cmd.add_argument('--dxc',type=Path)
    cmd.add_argument('--out',type=Path,default=Path('.'))
    cmd.add_argument('--check',action='store_true')
    cfg=cmd.parse_args()
    folder=cfg.out
    folder.mkdir(parents=True,exist_ok=True)
    verts,idx,srcHash=geometry(cfg.body)
    if cfg.check:
        raw=gzip.decompress((folder/'readback.raw.gz').read_bytes())
        info=json.loads((folder/'Result.json').read_text('utf8'))
        check(SHA(raw)==info['readback_sha256'] and srcHash==info['body_sha256'],'Wrong mesh or readback')
    else:
        check(cfg.dxc is not None,'Pass --dxc with the full path to dxcompiler.dll')
        code=compile_shader(cfg.dxc.resolve())
        with ExitStack() as stack:raw,info=run(stack,code,verts,idx)
        info.update(body_sha256=srcHash,vertices=len(verts)-3,triangles=len(idx)-1,shader_sha256=SHA(code),readback_sha256=SHA(raw),median_dispatch_ms=float(np.median(info['dispatch_ms'][1:])))
    evidence,probes=verify(raw,verts,idx)
    depth=plot(raw,verts,idx)
    print('Verified',evidence)
    if cfg.check:
        for k,v in evidence.items():
            check(np.allclose(v,info[k],atol=1e-6),k+' differs')
        check(depth==(folder/'Depth.png').read_bytes(),'Depth plot mismatch')
    else:
        info.update(evidence)
        (folder/'Depth.png').write_bytes(depth)
        (folder/'readback.raw.gz').write_bytes(gzip.compress(raw,compresslevel=8,mtime=0))
        (folder/'Result.json').write_bytes((json.dumps(info,indent=2)+'\n').encode())
        with (folder/'Samples.csv').open('w',encoding='utf8',newline='') as stream:
            w=csv.writer(stream,lineterminator='\n')
            w.writerow(['x','y','hit','gpu_t','cpu_t']);w.writerows(probes)
    print('GPU median ms',info['median_dispatch_ms'])
if __name__=='__main__':main()
