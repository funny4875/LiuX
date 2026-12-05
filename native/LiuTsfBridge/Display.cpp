#include "TextService.h"
#include <new>

class DisplayInfo final : public ITfDisplayAttributeInfo {
    long refs=1;
    bool selected;
public:
    explicit DisplayInfo(bool isSelected=false):selected(isSelected){DllAddRef();}
    ~DisplayInfo(){DllRelease();}
    STDMETHODIMP QueryInterface(REFIID id,void** out) override {
        if(!out)return E_POINTER;
        *out=nullptr;
        if(id==IID_IUnknown || id==IID_ITfDisplayAttributeInfo){*out=static_cast<ITfDisplayAttributeInfo*>(this);AddRef();return S_OK;}
        return E_NOINTERFACE;
    }
    STDMETHODIMP_(ULONG) AddRef() override{return InterlockedIncrement(&refs);}
    STDMETHODIMP_(ULONG) Release() override {long n=InterlockedDecrement(&refs);if(!n)delete this;return n;}
    STDMETHODIMP GetGUID(GUID* out) override {if(!out)return E_POINTER;*out=selected?GUID_LiuSelected:GUID_LiuDisplay;return S_OK;}
    STDMETHODIMP GetDescription(BSTR* out) override {if(!out)return E_POINTER;*out=SysAllocString(L"Liu composing");return *out?S_OK:E_OUTOFMEMORY;}
    STDMETHODIMP GetAttributeInfo(TF_DISPLAYATTRIBUTE* out) override {
        if(!out)return E_POINTER;
        *out=TF_DISPLAYATTRIBUTE{{TF_CT_NONE,0},{TF_CT_NONE,0},TF_LS_DOT,FALSE,{TF_CT_NONE,0},TF_ATTR_INPUT};
        if(selected){out->crBk.type=TF_CT_COLORREF;out->crBk.cr=RGB(200,220,255);out->bAttr=TF_ATTR_TARGET_CONVERTED;}
        return S_OK;
    }
    STDMETHODIMP SetAttributeInfo(const TF_DISPLAYATTRIBUTE*) override{return E_NOTIMPL;}
    STDMETHODIMP Reset() override{return S_OK;}
};
class DisplayEnum final : public IEnumTfDisplayAttributeInfo {
    long refs=1;
    int position=0;
public:
    DisplayEnum(){DllAddRef();}
    ~DisplayEnum(){DllRelease();}
    STDMETHODIMP QueryInterface(REFIID id,void** out) override {
        if(!out)return E_POINTER;
        *out=nullptr;
        if(id==IID_IUnknown || id==IID_IEnumTfDisplayAttributeInfo){*out=static_cast<IEnumTfDisplayAttributeInfo*>(this);AddRef();return S_OK;}
        return E_NOINTERFACE;
    }
    STDMETHODIMP_(ULONG) AddRef() override{return InterlockedIncrement(&refs);}
    STDMETHODIMP_(ULONG) Release() override{long n=InterlockedDecrement(&refs);if(!n)delete this;return n;}
    STDMETHODIMP Clone(IEnumTfDisplayAttributeInfo** out) override{
        if(!out)return E_POINTER;auto p=new(std::nothrow) DisplayEnum();if(!p)return E_OUTOFMEMORY;p->position=position;*out=p;return S_OK;
    }
    STDMETHODIMP Next(ULONG count,ITfDisplayAttributeInfo** out,ULONG* fetched) override{
        if(!out || (!fetched && count!=1))return E_POINTER;
        ULONG n=0;
        while(n<count && position<2)
        {
            out[n]=new(std::nothrow) DisplayInfo(position==1);
            if(!out[n])return E_OUTOFMEMORY;
            position++;n++;
        }
        if(fetched)*fetched=n;
        return n==count?S_OK:S_FALSE;
    }
    STDMETHODIMP Reset() override{position=0;return S_OK;}
    STDMETHODIMP Skip(ULONG count) override {ULONG available=2-position;position+=count<available?count:available;return count<=available?S_OK:S_FALSE;}
};
STDMETHODIMP UclTextService::EnumDisplayAttributeInfo(IEnumTfDisplayAttributeInfo** out){
    if(!out)return E_POINTER;*out=new(std::nothrow) DisplayEnum();return *out?S_OK:E_OUTOFMEMORY;
}
STDMETHODIMP UclTextService::GetDisplayAttributeInfo(REFGUID guid,ITfDisplayAttributeInfo** out){
    if(!out)return E_POINTER;*out=nullptr;if(guid!=GUID_LiuDisplay && guid!=GUID_LiuSelected)return E_INVALIDARG;
    *out=new(std::nothrow) DisplayInfo(guid==GUID_LiuSelected);return *out?S_OK:E_OUTOFMEMORY;
}
