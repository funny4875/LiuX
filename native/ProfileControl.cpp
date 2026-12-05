#include "LiuTsfBridge/Globals.h"
#include <atomic>
static ITfThreadMgr* manager=nullptr;
static ITfInputProcessorProfileMgr* profiles=nullptr;
static ITfInputProcessorProfiles* legacy=nullptr;
static TF_INPUTPROCESSORPROFILE previous={};
static bool hasPrevious=false;
static TfClientId threadClient=0;
static bool comInitialized=false;
static HKL previousLayout=nullptr;

extern "C" __declspec(dllexport) HRESULT WINAPI LiuActivate()
{
 if(profiles)return S_FALSE;
 HRESULT hr=CoInitializeEx(nullptr,COINIT_APARTMENTTHREADED);
 if(FAILED(hr) && hr!=RPC_E_CHANGED_MODE)return hr;
 comInitialized=SUCCEEDED(hr);
 hr=CoCreateInstance(CLSID_TF_ThreadMgr,nullptr,CLSCTX_INPROC_SERVER,IID_ITfThreadMgr,(void**)&manager);
 if(SUCCEEDED(hr))hr=manager->Activate(&threadClient);
 if(SUCCEEDED(hr))hr=CoCreateInstance(CLSID_TF_InputProcessorProfiles,nullptr,CLSCTX_INPROC_SERVER,IID_ITfInputProcessorProfiles,(void**)&legacy);
 if(SUCCEEDED(hr))hr=legacy->QueryInterface(IID_ITfInputProcessorProfileMgr,(void**)&profiles);
 if(FAILED(hr))return hr;
 previousLayout=GetKeyboardLayout(0);
 HRESULT previousStatus=profiles->GetActiveProfile(GUID_TFCAT_TIP_KEYBOARD,&previous);
 hasPrevious=previousStatus==S_OK;
 legacy->EnableLanguageProfile(CLSID_UclTsfBridge,0x0404,GUID_PROFILE_UclTsfBridge,TRUE); hr=legacy->ChangeCurrentLanguage(0x0404);
 if(SUCCEEDED(hr))
  hr=profiles->ActivateProfile(TF_PROFILETYPE_INPUTPROCESSOR,0x0404,CLSID_UclTsfBridge,GUID_PROFILE_UclTsfBridge,nullptr,0x20000000);
 return hr;
}
extern "C" __declspec(dllexport) HRESULT WINAPI LiuRestore()
{
 HRESULT hr=S_OK;
 if(profiles && hasPrevious)
 {
  if(legacy)legacy->ChangeCurrentLanguage(previous.langid);
  hr=profiles->ActivateProfile(previous.dwProfileType,previous.langid,previous.clsid,previous.guidProfile,previous.hkl,0x20000000|0x4);
 }
 if(profiles && !hasPrevious && previousLayout)
 {
  LANGID language=LOWORD(reinterpret_cast<ULONG_PTR>(previousLayout));
  if(legacy)legacy->ChangeCurrentLanguage(language);
  hr=profiles->ActivateProfile(TF_PROFILETYPE_KEYBOARDLAYOUT,language,GUID_NULL,GUID_NULL,previousLayout,0x20000000|0x4);
 }
 if(profiles){profiles->Release();profiles=nullptr;}
 if(legacy){legacy->Release();legacy=nullptr;}
 if(manager){manager->Deactivate();manager->Release();manager=nullptr;}
 hasPrevious=false;previousLayout=nullptr;
 if(comInitialized){CoUninitialize();comInitialized=false;}
 return hr;
}


