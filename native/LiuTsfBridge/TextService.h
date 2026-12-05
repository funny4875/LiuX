#pragma once

#include "Globals.h"
#include <atomic>
#include <mutex>
#include <string>

class UclTextService;
struct PendingEdit
{
    std::atomic<long> refs{1};
    std::atomic<int> state{0};
    HANDLE eventHandle;
    HRESULT result=E_FAIL;
    std::wstring text;
    explicit PendingEdit(const std::wstring& value):eventHandle(CreateEventW(nullptr,TRUE,FALSE,nullptr)),text(value){}
    ~PendingEdit(){if(eventHandle)CloseHandle(eventHandle);}
    void AddRef(){++refs;}
    void Release(){if(--refs==0)delete this;}
    bool Start(){int waiting=0;return state.compare_exchange_strong(waiting,1);}
    void Finish(HRESULT value){result=value;state.store(2);SetEvent(eventHandle);}
    bool Cancel(){int waiting=0;return state.compare_exchange_strong(waiting,3);}
};

class UclEditSession final : public ITfEditSession
{
public:
    UclEditSession(UclTextService* owner, ITfContext* context, PendingEdit* request);

    STDMETHODIMP QueryInterface(REFIID riid, void** ppvObject) override;
    STDMETHODIMP_(ULONG) AddRef() override;
    STDMETHODIMP_(ULONG) Release() override;
    STDMETHODIMP DoEditSession(TfEditCookie ec) override;

private:
    std::atomic<long> _refCount{ 1 };
    UclTextService* _owner = nullptr;
    ITfContext* _context = nullptr;
    PendingEdit* _request=nullptr;
};

class UclTextService final :
    public ITfTextInputProcessor,
    public ITfThreadMgrEventSink,
    public ITfKeyEventSink,
    public ITfCompositionSink,
    public ITfDisplayAttributeProvider
{
public:
    UclTextService();
    ~UclTextService();

    STDMETHODIMP QueryInterface(REFIID riid, void** ppvObject) override;
    STDMETHODIMP_(ULONG) AddRef() override;
    STDMETHODIMP_(ULONG) Release() override;

    STDMETHODIMP Activate(ITfThreadMgr* threadMgr, TfClientId clientId) override;
    STDMETHODIMP Deactivate() override;

    STDMETHODIMP OnInitDocumentMgr(ITfDocumentMgr* docMgr) override;
    STDMETHODIMP OnUninitDocumentMgr(ITfDocumentMgr* docMgr) override;
    STDMETHODIMP OnSetFocus(ITfDocumentMgr* docMgrFocus, ITfDocumentMgr* docMgrPrevFocus) override;
    STDMETHODIMP OnPushContext(ITfContext* context) override;
    STDMETHODIMP OnPopContext(ITfContext* context) override;

    STDMETHODIMP OnSetFocus(BOOL foreground) override;
    STDMETHODIMP OnTestKeyDown(ITfContext* context, WPARAM wParam, LPARAM lParam, BOOL* eaten) override;
    STDMETHODIMP OnKeyDown(ITfContext* context, WPARAM wParam, LPARAM lParam, BOOL* eaten) override;
    STDMETHODIMP OnTestKeyUp(ITfContext* context, WPARAM wParam, LPARAM lParam, BOOL* eaten) override;
    STDMETHODIMP OnKeyUp(ITfContext* context, WPARAM wParam, LPARAM lParam, BOOL* eaten) override;
    STDMETHODIMP OnPreservedKey(ITfContext* context, REFGUID rguid, BOOL* eaten) override;

    STDMETHODIMP OnCompositionTerminated(TfEditCookie ec, ITfComposition* composition) override;
    STDMETHODIMP EnumDisplayAttributeInfo(IEnumTfDisplayAttributeInfo** enumerator) override;
    STDMETHODIMP GetDisplayAttributeInfo(REFGUID guid, ITfDisplayAttributeInfo** info) override;
    HRESULT CommitText(PendingEdit* request);
    HRESULT UpdateComposition(ITfContext* context, TfEditCookie ec, const std::wstring& text);

    HRESULT InsertText(ITfContext* context, TfEditCookie ec, const std::wstring& text);
    bool HasContext();
    void PipeLoop();

private:
    void AdviseSinks();
    void UnadviseSinks();
    void SetFocusContext(ITfContext* context);
    void UpdateFocusContext(ITfDocumentMgr* docMgr);
    void StartPipeServer();
    void StopPipeServer();
    std::string HandlePipeRequest(const std::string& request);

    static LRESULT CALLBACK WndProc(HWND hwnd, UINT msg, WPARAM wp, LPARAM lp);


private:
    std::atomic<long> _refCount{ 1 };
    ITfThreadMgr* _threadMgr = nullptr;
    TfClientId _clientId = TF_CLIENTID_NULL;
    DWORD _threadMgrSinkCookie = TF_INVALID_COOKIE;
    bool _keySinkAdvised = false;
    ITfContext* _focusContext = nullptr;
    std::mutex _contextMutex;

    HANDLE _pipeThread = nullptr;
    HANDLE _pipeStopEvent = nullptr;
    HWND _msgHwnd = nullptr;
    ITfComposition* _composition = nullptr;
    ITfContext* _compositionContext = nullptr;
    std::wstring _originalText;
};

class UclClassFactory final : public IClassFactory
{
public:
    UclClassFactory();
    ~UclClassFactory();

    STDMETHODIMP QueryInterface(REFIID riid, void** ppvObject) override;
    STDMETHODIMP_(ULONG) AddRef() override;
    STDMETHODIMP_(ULONG) Release() override;
    STDMETHODIMP CreateInstance(IUnknown* outer, REFIID riid, void** ppvObject) override;
    STDMETHODIMP LockServer(BOOL lock) override;

private:
    std::atomic<long> _refCount{ 1 };
};
