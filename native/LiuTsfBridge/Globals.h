#pragma once

#include <windows.h>
#include <msctf.h>

inline const CLSID CLSID_UclTsfBridge =
{0xd3ad57e1,0x0d2b,0x4c03,{0xb2,0x36,0x42,0xea,0x0e,0x87,0x45,0xb2}};
inline const GUID GUID_PROFILE_UclTsfBridge =
{0x05d358ce,0xd2a6,0x439e,{0xb8,0xe5,0xe5,0xfb,0xad,0x8b,0x2d,0x74}};
inline const GUID GUID_LiuDisplay =
{0x60ec15fc,0xaeb3,0x4f6b,{0xb3,0x6e,0x7f,0x92,0x0b,0x0b,0xfd,0x7d}};
inline const GUID GUID_LiuSelected =
{0xbeb29d8b,0x3b12,0x4775,{0xa4,0x68,0xf1,0x29,0xd8,0x80,0xc9,0x72}};
constexpr wchar_t kServiceName[] = L"LiuX";
constexpr wchar_t kPipeName[] = L"\\\\.\\pipe\\liux_tsf";
extern HINSTANCE g_hInst;
extern long g_dllRefCount;

void DllAddRef();
void DllRelease();

#ifndef TF_CLIENTID_NULL
#define TF_CLIENTID_NULL 0
#endif

#ifndef __ITfDisplayAttributeProvider_INTERFACE_DEFINED__
#define __ITfDisplayAttributeProvider_INTERFACE_DEFINED__
inline const IID IID_ITfDisplayAttributeProvider =
{0xfee47777,0x163c,0x4769,{0x99,0x6a,0x6e,0x9c,0x50,0xad,0x8f,0x54}};
struct ITfDisplayAttributeProvider : public IUnknown
{
    virtual HRESULT STDMETHODCALLTYPE EnumDisplayAttributeInfo(IEnumTfDisplayAttributeInfo**) = 0;
    virtual HRESULT STDMETHODCALLTYPE GetDisplayAttributeInfo(REFGUID,ITfDisplayAttributeInfo**) = 0;
};
#endif
#ifndef TF_INVALID_GUIDATOM
#define TF_INVALID_GUIDATOM 0
#endif

inline const GUID LiuTransitoryParent =
{0x8be347f8,0xc7a0,0x11d7,{0xb4,0x08,0x00,0x06,0x5b,0x84,0x43,0x5c}};


