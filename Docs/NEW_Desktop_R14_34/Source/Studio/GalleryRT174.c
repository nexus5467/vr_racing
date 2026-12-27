// NEW R14.34. Private Vulkan compute context. No Unity graphics state, surface or presentation.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdint.h>
#include <string.h>
#define VK_NO_PROTOTYPES
#include "vulkan_core.h"
#include "shader174.h"
#define API __declspec(dllexport)
#define VK(F) PFN_vk##F F
#define REQUIRE(v) do{if(!(v))return -__LINE__;}while(0)
#define TRY(v) REQUIRE((v)==VK_SUCCESS)
#define GLOBAL(f) PFN_vk##f f=(PFN_vk##f)get(0,"vk"#f);REQUIRE(f)
#define INST(f) PFN_vk##f f=(PFN_vk##f)get(c->in,"vk"#f);REQUIRE(f)
#define DEV(f) c->f=(PFN_vk##f)GetDeviceProcAddr(c->dev,"vk"#f);REQUIRE(c->f)
#define CALL(f,...) c->f(c->dev,__VA_ARGS__)
#define PIX (400*320*4)
typedef struct {VkBuffer buf;VkDeviceMemory mem;uint64_t addr;void *map;} Buf;
#define LIST(F) F(CreateBuffer);F(DestroyBuffer);F(GetBufferMemoryRequirements);F(AllocateMemory);F(FreeMemory);F(BindBufferMemory);F(MapMemory);F(UnmapMemory);F(GetBufferDeviceAddress);F(CreateAccelerationStructureKHR);F(DestroyAccelerationStructureKHR);F(GetAccelerationStructureBuildSizesKHR);F(GetAccelerationStructureDeviceAddressKHR);F(CmdBuildAccelerationStructuresKHR);F(CreateCommandPool);F(DestroyCommandPool);F(AllocateCommandBuffers);F(BeginCommandBuffer);F(EndCommandBuffer);F(ResetCommandPool);F(CmdPipelineBarrier);F(CreateFence);F(ResetFences);F(WaitForFences);F(DestroyFence);F(QueueSubmit);F(GetDeviceQueue);F(CreateDescriptorSetLayout);F(DestroyDescriptorSetLayout);F(CreatePipelineLayout);F(DestroyPipelineLayout);F(CreateComputePipelines);F(DestroyPipeline);F(CreateShaderModule);F(DestroyShaderModule);F(CreateDescriptorPool);F(DestroyDescriptorPool);F(AllocateDescriptorSets);F(UpdateDescriptorSets);F(CmdBindPipeline);F(CmdBindDescriptorSets);F(CmdPushConstants);F(CmdDispatch)
typedef struct {
 HMODULE lib; VkInstance in;VkDevice dev; VkQueue queue; VkPhysicalDeviceMemoryProperties memory;
 VkCommandPool pool;VkCommandBuffer cmd;VkFence fence;
 VkAccelerationStructureKHR bottom,top;
 VkDescriptorSetLayout dsl;VkPipelineLayout pl;VkPipeline pipe;VkShaderModule shader;
 VkDescriptorPool dp;VkDescriptorSet set;
 Buf b[12];int used;uint32_t alignment;
 VK(DestroyInstance);VK(DestroyDevice);VK(DeviceWaitIdle);
 LIST(VK);
} Lab;
static int init(Lab *c){
 c->lib=LoadLibraryExW(L"vulkan-1.dll",NULL,LOAD_LIBRARY_SEARCH_SYSTEM32);REQUIRE(c->lib);
 PFN_vkGetInstanceProcAddr get=(PFN_vkGetInstanceProcAddr)GetProcAddress(c->lib,"vkGetInstanceProcAddr");
 REQUIRE(get); GLOBAL(CreateInstance);
 VkApplicationInfo a={.sType=VK_STRUCTURE_TYPE_APPLICATION_INFO,.pApplicationName="VR Racing 812 Gallery",.apiVersion=VK_API_VERSION_1_2};
 VkInstanceCreateInfo ii={.sType=VK_STRUCTURE_TYPE_INSTANCE_CREATE_INFO,.pApplicationInfo=&a};
 TRY(CreateInstance(&ii,0,&c->in));c->DestroyInstance=(PFN_vkDestroyInstance)get(c->in,"vkDestroyInstance");
 INST(EnumeratePhysicalDevices);INST(GetPhysicalDeviceFeatures2);INST(GetPhysicalDeviceProperties2);
 INST(GetPhysicalDeviceQueueFamilyProperties);INST(GetPhysicalDeviceMemoryProperties);INST(CreateDevice);INST(GetDeviceProcAddr);
 uint32_t n=16;VkPhysicalDevice gpu[16];TRY(EnumeratePhysicalDevices(c->in,&n,gpu));
 uint32_t family=0;VkPhysicalDevice chosen=0;
 for(uint32_t i=0;i<n&&!chosen;i++){
   VkPhysicalDeviceAccelerationStructurePropertiesKHR p={.sType=VK_STRUCTURE_TYPE_PHYSICAL_DEVICE_ACCELERATION_STRUCTURE_PROPERTIES_KHR};
   VkPhysicalDeviceProperties2 pp={.sType=VK_STRUCTURE_TYPE_PHYSICAL_DEVICE_PROPERTIES_2,.pNext=&p};
   GetPhysicalDeviceProperties2(gpu[i],&pp);
   if(pp.properties.apiVersion<VK_API_VERSION_1_2||pp.properties.deviceType!=VK_PHYSICAL_DEVICE_TYPE_DISCRETE_GPU)continue;
   VkPhysicalDeviceRayQueryFeaturesKHR r={.sType=VK_STRUCTURE_TYPE_PHYSICAL_DEVICE_RAY_QUERY_FEATURES_KHR};
   VkPhysicalDeviceAccelerationStructureFeaturesKHR s={.sType=VK_STRUCTURE_TYPE_PHYSICAL_DEVICE_ACCELERATION_STRUCTURE_FEATURES_KHR,.pNext=&r};
   VkPhysicalDeviceBufferDeviceAddressFeatures b={.sType=VK_STRUCTURE_TYPE_PHYSICAL_DEVICE_BUFFER_DEVICE_ADDRESS_FEATURES,.pNext=&s};
   VkPhysicalDeviceFeatures2 f={.sType=VK_STRUCTURE_TYPE_PHYSICAL_DEVICE_FEATURES_2,.pNext=&b};GetPhysicalDeviceFeatures2(gpu[i],&f);
   if(!b.bufferDeviceAddress||!s.accelerationStructure||!r.rayQuery||!p.minAccelerationStructureScratchOffsetAlignment)continue;
   VkQueueFamilyProperties prop[32];uint32_t m=32;GetPhysicalDeviceQueueFamilyProperties(gpu[i],&m,prop);
   for(int j=0;j<m;j++)if(prop[j].queueFlags&VK_QUEUE_COMPUTE_BIT){chosen=gpu[i];family=j;c->alignment=p.minAccelerationStructureScratchOffsetAlignment;break;}
 }
 REQUIRE(chosen);GetPhysicalDeviceMemoryProperties(chosen,&c->memory);
 VkPhysicalDeviceRayQueryFeaturesKHR r={.sType=VK_STRUCTURE_TYPE_PHYSICAL_DEVICE_RAY_QUERY_FEATURES_KHR,.rayQuery=1};
 VkPhysicalDeviceAccelerationStructureFeaturesKHR s={.sType=VK_STRUCTURE_TYPE_PHYSICAL_DEVICE_ACCELERATION_STRUCTURE_FEATURES_KHR,.pNext=&r,.accelerationStructure=1};
 VkPhysicalDeviceBufferDeviceAddressFeatures b={.sType=VK_STRUCTURE_TYPE_PHYSICAL_DEVICE_BUFFER_DEVICE_ADDRESS_FEATURES,.pNext=&s,.bufferDeviceAddress=1};
 float priority=.32f;
 VkDeviceQueueCreateInfo qi={.sType=VK_STRUCTURE_TYPE_DEVICE_QUEUE_CREATE_INFO,.queueFamilyIndex=family,.queueCount=1,.pQueuePriorities=&priority};
 const char *extensions[]={"VK_KHR_acceleration_structure","VK_KHR_deferred_host_operations","VK_KHR_ray_query"};
 VkDeviceCreateInfo di={.sType=VK_STRUCTURE_TYPE_DEVICE_CREATE_INFO,.pNext=&b,.queueCreateInfoCount=1,.pQueueCreateInfos=&qi,.enabledExtensionCount=3,.ppEnabledExtensionNames=extensions};
 TRY(CreateDevice(chosen,&di,0,&c->dev));DEV(DestroyDevice);DEV(DeviceWaitIdle);LIST(DEV);
 CALL(GetDeviceQueue,family,0,&c->queue);
 VkCommandPoolCreateInfo pi={.sType=VK_STRUCTURE_TYPE_COMMAND_POOL_CREATE_INFO,.queueFamilyIndex=family};
 TRY(CALL(CreateCommandPool,&pi,0,&c->pool));
 VkCommandBufferAllocateInfo ca={.sType=VK_STRUCTURE_TYPE_COMMAND_BUFFER_ALLOCATE_INFO,.commandPool=c->pool,.level=VK_COMMAND_BUFFER_LEVEL_PRIMARY,.commandBufferCount=1};
 TRY(CALL(AllocateCommandBuffers,&ca,&c->cmd));
 VkFenceCreateInfo fi={.sType=VK_STRUCTURE_TYPE_FENCE_CREATE_INFO};
 TRY(CALL(CreateFence,&fi,0,&c->fence));return 1;
}
static int buffer(Lab *c,Buf *b,size_t size,VkBufferUsageFlags usage,int visible,const void* src){
 VkBufferCreateInfo info={.sType=VK_STRUCTURE_TYPE_BUFFER_CREATE_INFO,.size=size,.usage=usage|VK_BUFFER_USAGE_SHADER_DEVICE_ADDRESS_BIT,.sharingMode=VK_SHARING_MODE_EXCLUSIVE};
 TRY(CALL(CreateBuffer,&info,0,&b->buf));
 VkMemoryRequirements m;CALL(GetBufferMemoryRequirements,b->buf,&m);
 unsigned flags=visible?(VK_MEMORY_PROPERTY_HOST_VISIBLE_BIT|VK_MEMORY_PROPERTY_HOST_COHERENT_BIT):VK_MEMORY_PROPERTY_DEVICE_LOCAL_BIT;
 unsigned k=0;
 // Prefer device-local visible memory for the static vertex/index data when a
 // large PCIe BAR is available. Keep host-cached readback on ordinary RAM.
 if(visible&&src&&size>4096){
   unsigned optimal=flags|VK_MEMORY_PROPERTY_DEVICE_LOCAL_BIT;
   for(unsigned j=0;j<c->memory.memoryTypeCount;j++){
     if((m.memoryTypeBits&(1u<<j))&&(c->memory.memoryTypes[j].propertyFlags&optimal)==optimal){
       unsigned h=c->memory.memoryTypes[j].heapIndex;
       if(c->memory.memoryHeaps[h].size>=1073741824ull){flags=optimal;break;}
     }
   }
 }
 for(;k<c->memory.memoryTypeCount;k++)if((m.memoryTypeBits&(1u<<k))&&(c->memory.memoryTypes[k].propertyFlags&flags)==flags)break;
 REQUIRE(k<c->memory.memoryTypeCount);
 VkMemoryAllocateFlagsInfo af={.sType=VK_STRUCTURE_TYPE_MEMORY_ALLOCATE_FLAGS_INFO,.flags=VK_MEMORY_ALLOCATE_DEVICE_ADDRESS_BIT};
 VkMemoryAllocateInfo ai={.sType=VK_STRUCTURE_TYPE_MEMORY_ALLOCATE_INFO,.pNext=&af,.allocationSize=m.size,.memoryTypeIndex=k};
 TRY(CALL(AllocateMemory,&ai,0,&b->mem));TRY(CALL(BindBufferMemory,b->buf,b->mem,0));
 VkBufferDeviceAddressInfo da={.sType=VK_STRUCTURE_TYPE_BUFFER_DEVICE_ADDRESS_INFO,.buffer=b->buf};b->addr=CALL(GetBufferDeviceAddress,&da);
 REQUIRE(b->addr);if(visible){TRY(CALL(MapMemory,b->mem,0,size,0,&b->map));if(src)memcpy(b->map,src,size);else memset(b->map,0,size);}
 return 1;
}
static int start(Lab *c){
 TRY(CALL(ResetCommandPool,c->pool,0));TRY(CALL(ResetFences,1,&c->fence));
 VkCommandBufferBeginInfo bb={.sType=VK_STRUCTURE_TYPE_COMMAND_BUFFER_BEGIN_INFO,.flags=VK_COMMAND_BUFFER_USAGE_ONE_TIME_SUBMIT_BIT};
 TRY(c->BeginCommandBuffer(c->cmd,&bb));return 1;
}
static int submit(Lab *c){
 TRY(c->EndCommandBuffer(c->cmd));
 VkSubmitInfo s={.sType=VK_STRUCTURE_TYPE_SUBMIT_INFO,.commandBufferCount=1,.pCommandBuffers=&c->cmd};
 TRY(c->QueueSubmit(c->queue,1,&s,c->fence));TRY(CALL(WaitForFences,1,&c->fence,1,3000000000ull));return 1;
}
static void barrier(Lab *c,unsigned from,unsigned to,unsigned writes,unsigned reads){
 VkMemoryBarrier m={.sType=VK_STRUCTURE_TYPE_MEMORY_BARRIER,.srcAccessMask=writes,.dstAccessMask=reads};
 c->CmdPipelineBarrier(c->cmd,from,to,0,1,&m,0,0,0,0);
}
#define CHECK(x) do{int status=(x);if(status<1)return status;}while(0)
static int accel(Lab *c,int top,unsigned nv,unsigned count){
 VkAccelerationStructureGeometryKHR g={.sType=VK_STRUCTURE_TYPE_ACCELERATION_STRUCTURE_GEOMETRY_KHR,.flags=VK_GEOMETRY_OPAQUE_BIT_KHR};
 if(!top){
   g.geometryType=VK_GEOMETRY_TYPE_TRIANGLES_KHR;
   g.geometry.triangles=(VkAccelerationStructureGeometryTrianglesDataKHR){.sType=VK_STRUCTURE_TYPE_ACCELERATION_STRUCTURE_GEOMETRY_TRIANGLES_DATA_KHR,.vertexFormat=VK_FORMAT_R32G32B32_SFLOAT,.vertexData.deviceAddress=c->b[0].addr,.vertexStride=32,.maxVertex=nv-1,.indexType=VK_INDEX_TYPE_UINT32,.indexData.deviceAddress=c->b[1].addr};
 }else{
   VkAccelerationStructureDeviceAddressInfoKHR ad={.sType=VK_STRUCTURE_TYPE_ACCELERATION_STRUCTURE_DEVICE_ADDRESS_INFO_KHR,.accelerationStructure=c->bottom};
   VkAccelerationStructureInstanceKHR inst={.mask=255,.flags=VK_GEOMETRY_INSTANCE_TRIANGLE_FACING_CULL_DISABLE_BIT_KHR,.accelerationStructureReference=CALL(GetAccelerationStructureDeviceAddressKHR,&ad)};
   for(int i=0;i<3;i++)inst.transform.matrix[i][i]=1;
   CHECK(buffer(c,&c->b[8],sizeof(inst),VK_BUFFER_USAGE_ACCELERATION_STRUCTURE_BUILD_INPUT_READ_ONLY_BIT_KHR,1,&inst));
   g.geometryType=VK_GEOMETRY_TYPE_INSTANCES_KHR;
   g.geometry.instances=(VkAccelerationStructureGeometryInstancesDataKHR){.sType=VK_STRUCTURE_TYPE_ACCELERATION_STRUCTURE_GEOMETRY_INSTANCES_DATA_KHR,.data.deviceAddress=c->b[8].addr};
 }
 VkAccelerationStructureBuildGeometryInfoKHR bi={.sType=VK_STRUCTURE_TYPE_ACCELERATION_STRUCTURE_BUILD_GEOMETRY_INFO_KHR,.type=top?VK_ACCELERATION_STRUCTURE_TYPE_TOP_LEVEL_KHR:VK_ACCELERATION_STRUCTURE_TYPE_BOTTOM_LEVEL_KHR,.mode=VK_BUILD_ACCELERATION_STRUCTURE_MODE_BUILD_KHR,.flags=VK_BUILD_ACCELERATION_STRUCTURE_PREFER_FAST_TRACE_BIT_KHR,.geometryCount=1,.pGeometries=&g};
 VkAccelerationStructureBuildSizesInfoKHR sizes={.sType=VK_STRUCTURE_TYPE_ACCELERATION_STRUCTURE_BUILD_SIZES_INFO_KHR};
 c->GetAccelerationStructureBuildSizesKHR(c->dev,VK_ACCELERATION_STRUCTURE_BUILD_TYPE_DEVICE_KHR,&bi,&count,&sizes);
 REQUIRE(sizes.accelerationStructureSize&&sizes.buildScratchSize);
 Buf *store=&c->b[4+top*2],*scratch=store+1;
 CHECK(buffer(c,store,sizes.accelerationStructureSize,VK_BUFFER_USAGE_ACCELERATION_STRUCTURE_STORAGE_BIT_KHR,0,0));
 CHECK(buffer(c,scratch,sizes.buildScratchSize+c->alignment,VK_BUFFER_USAGE_STORAGE_BUFFER_BIT,0,0));
 VkAccelerationStructureCreateInfoKHR ai={.sType=VK_STRUCTURE_TYPE_ACCELERATION_STRUCTURE_CREATE_INFO_KHR,.buffer=store->buf,.size=sizes.accelerationStructureSize,.type=bi.type};
 VkAccelerationStructureKHR *out=top?&c->top:&c->bottom;
 TRY(CALL(CreateAccelerationStructureKHR,&ai,0,out));bi.dstAccelerationStructure=*out;
 uint64_t mask=c->alignment-1;
 bi.scratchData.deviceAddress=(scratch->addr+mask)&~mask;
 VkAccelerationStructureBuildRangeInfoKHR range={.primitiveCount=count};const VkAccelerationStructureBuildRangeInfoKHR *pr=&range;
 c->CmdBuildAccelerationStructuresKHR(c->cmd,1,&bi,&pr);
 barrier(c,VK_PIPELINE_STAGE_ACCELERATION_STRUCTURE_BUILD_BIT_KHR,VK_PIPELINE_STAGE_ACCELERATION_STRUCTURE_BUILD_BIT_KHR|VK_PIPELINE_STAGE_COMPUTE_SHADER_BIT,VK_ACCESS_ACCELERATION_STRUCTURE_WRITE_BIT_KHR,VK_ACCESS_ACCELERATION_STRUCTURE_READ_BIT_KHR);
 return 1;
}
static int pipeline(Lab *c){
 VkDescriptorSetLayoutBinding bind[5]={0};
 for(int i=0;i<5;i++)bind[i]=(VkDescriptorSetLayoutBinding){.binding=i,.descriptorType=i?VK_DESCRIPTOR_TYPE_STORAGE_BUFFER:VK_DESCRIPTOR_TYPE_ACCELERATION_STRUCTURE_KHR,.descriptorCount=1,.stageFlags=VK_SHADER_STAGE_COMPUTE_BIT};
 VkDescriptorSetLayoutCreateInfo lc={.sType=VK_STRUCTURE_TYPE_DESCRIPTOR_SET_LAYOUT_CREATE_INFO,.bindingCount=5,.pBindings=bind};
 TRY(CALL(CreateDescriptorSetLayout,&lc,0,&c->dsl));
 VkPushConstantRange range={VK_SHADER_STAGE_COMPUTE_BIT,0,32};
 VkPipelineLayoutCreateInfo pc={.sType=VK_STRUCTURE_TYPE_PIPELINE_LAYOUT_CREATE_INFO,.setLayoutCount=1,.pSetLayouts=&c->dsl,.pushConstantRangeCount=1,.pPushConstantRanges=&range};
 TRY(CALL(CreatePipelineLayout,&pc,0,&c->pl));
 VkShaderModuleCreateInfo sm={.sType=VK_STRUCTURE_TYPE_SHADER_MODULE_CREATE_INFO,.codeSize=sizeof(shaderCode),.pCode=shaderCode};
 TRY(CALL(CreateShaderModule,&sm,0,&c->shader));
 VkComputePipelineCreateInfo cp={.sType=VK_STRUCTURE_TYPE_COMPUTE_PIPELINE_CREATE_INFO,.layout=c->pl,.stage={.sType=VK_STRUCTURE_TYPE_PIPELINE_SHADER_STAGE_CREATE_INFO,.stage=VK_SHADER_STAGE_COMPUTE_BIT,.module=c->shader,.pName="main"}};
 TRY(CALL(CreateComputePipelines,VK_NULL_HANDLE,1,&cp,0,&c->pipe));
 VkDescriptorPoolSize pool[2]={{VK_DESCRIPTOR_TYPE_ACCELERATION_STRUCTURE_KHR,1},{VK_DESCRIPTOR_TYPE_STORAGE_BUFFER,4}};
 VkDescriptorPoolCreateInfo pi={.sType=VK_STRUCTURE_TYPE_DESCRIPTOR_POOL_CREATE_INFO,.maxSets=1,.poolSizeCount=2,.pPoolSizes=pool};
 TRY(CALL(CreateDescriptorPool,&pi,0,&c->dp));
 VkDescriptorSetAllocateInfo ai={.sType=VK_STRUCTURE_TYPE_DESCRIPTOR_SET_ALLOCATE_INFO,.descriptorPool=c->dp,.descriptorSetCount=1,.pSetLayouts=&c->dsl};
 TRY(CALL(AllocateDescriptorSets,&ai,&c->set));
 VkWriteDescriptorSetAccelerationStructureKHR ac={.sType=VK_STRUCTURE_TYPE_WRITE_DESCRIPTOR_SET_ACCELERATION_STRUCTURE_KHR,.accelerationStructureCount=1,.pAccelerationStructures=&c->top};
 VkWriteDescriptorSet writes[5];VkDescriptorBufferInfo info[4];
 for(int i=0;i<5;i++){
  if(i)info[i-1]=(VkDescriptorBufferInfo){c->b[i-1].buf,0,VK_WHOLE_SIZE};
  writes[i]=(VkWriteDescriptorSet){.sType=VK_STRUCTURE_TYPE_WRITE_DESCRIPTOR_SET,.pNext=i?NULL:&ac,.dstSet=c->set,.dstBinding=i,.descriptorCount=1,.descriptorType=bind[i].descriptorType,.pBufferInfo=i?&info[i-1]:NULL};
 }
 CALL(UpdateDescriptorSets,5,writes,0,0);return 1;
}
API void GalleryClose(Lab *c){
 if(!c)return;
 if(c->dev){
  if(c->DeviceWaitIdle)c->DeviceWaitIdle(c->dev);
  if(c->pipe)CALL(DestroyPipeline,c->pipe,0);
  if(c->shader)CALL(DestroyShaderModule,c->shader,0);
  if(c->dp)CALL(DestroyDescriptorPool,c->dp,0);
  if(c->pl)CALL(DestroyPipelineLayout,c->pl,0);
  if(c->dsl)CALL(DestroyDescriptorSetLayout,c->dsl,0);
  if(c->pool)CALL(DestroyCommandPool,c->pool,0);
  if(c->fence)CALL(DestroyFence,c->fence,0);
  if(c->top)CALL(DestroyAccelerationStructureKHR,c->top,0);
  if(c->bottom)CALL(DestroyAccelerationStructureKHR,c->bottom,0);
  for(int i=0;i<12;i++){
   Buf *b=c->b+i;
   if(b->map)CALL(UnmapMemory,b->mem);
   if(b->buf)CALL(DestroyBuffer,b->buf,0);
   if(b->mem)CALL(FreeMemory,b->mem,0);
  }
  if(c->DestroyDevice)c->DestroyDevice(c->dev,0);
 }
 if(c->in&&c->DestroyInstance)c->DestroyInstance(c->in,0);
 if(c->lib)FreeLibrary(c->lib);
 free(c);
}
API int GalleryOpen(Lab **ptr,float *v,int nv,uint32_t *idx,int ni){
 REQUIRE(ptr&&v&&idx&&nv>2&&nv<1000000&&ni>0&&!(ni%3)&&ni<4000000);
 for(int i=0;i<ni;i++)REQUIRE(idx[i]<(uint32_t)nv);
 Lab *c=calloc(1,sizeof(Lab));REQUIRE(c);*ptr=c;
 CHECK(init(c));
 unsigned usage=VK_BUFFER_USAGE_STORAGE_BUFFER_BIT|VK_BUFFER_USAGE_ACCELERATION_STRUCTURE_BUILD_INPUT_READ_ONLY_BIT_KHR;
 CHECK(buffer(c,&c->b[0],nv*32,usage,1,v));CHECK(buffer(c,&c->b[1],ni*4,usage,1,idx));
 for(int i=2;i<=3;i++)CHECK(buffer(c,&c->b[i],PIX,VK_BUFFER_USAGE_STORAGE_BUFFER_BIT,1,NULL));
 CHECK(start(c));CHECK(accel(c,0,nv,ni/3));CHECK(accel(c,1,0,1));CHECK(submit(c));
 return pipeline(c);
}
API int GalleryTrace174(Lab *c,const float *in,void *out,void *raw){
 REQUIRE(c&&in&&out&&c->pipe);CHECK(start(c));
 c->CmdBindPipeline(c->cmd,VK_PIPELINE_BIND_POINT_COMPUTE,c->pipe);
 c->CmdBindDescriptorSets(c->cmd,VK_PIPELINE_BIND_POINT_COMPUTE,c->pl,0,1,&c->set,0,NULL);
 float pc[8];memcpy(pc,in,32);pc[7]=0;
 for(int i=0;i<2;i++){
  if(i)pc[7]=in[7];
  c->CmdPushConstants(c->cmd,c->pl,VK_SHADER_STAGE_COMPUTE_BIT,0,32,pc);
  c->CmdDispatch(c->cmd,50,40,1);
  barrier(c,VK_PIPELINE_STAGE_COMPUTE_SHADER_BIT,VK_PIPELINE_STAGE_COMPUTE_SHADER_BIT|VK_PIPELINE_STAGE_HOST_BIT,VK_ACCESS_SHADER_WRITE_BIT,VK_ACCESS_SHADER_READ_BIT|VK_ACCESS_HOST_READ_BIT);
 }
 CHECK(submit(c));memcpy(out,c->b[3].map,PIX);if(raw)memcpy(raw,c->b[2].map,PIX);return 1;
}
