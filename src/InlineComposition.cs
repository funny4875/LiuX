using System;
using System.Collections.Generic;
using System.Linq;

// State for one uncommitted input context.  The caller owns the TSF transaction.
internal sealed class InlineComposition
{
    readonly CompositionEditor editor=new CompositionEditor();
    readonly Func<string,List<string>> singleLookup;
    readonly Func<IList<string>,List<string>> phraseLookup;
    string pending="";
    List<string> candidates=new List<string>();
    bool choosing;
    bool manuallyChosen;

    public InlineComposition(Func<string,List<string>> singles,Func<IList<string>,List<string>> phrases)
    {singleLookup=singles;phraseLookup=phrases;}

    public bool Active {get{return editor.Count>0 || pending.Length>0;}}
    public bool Choosing {get{return choosing;}}
    public string Pending {get{return pending;}}
    public List<string> Candidates {get{return candidates;}}
    public string AllCodes {get{return string.Join("|",editor.AllCodes);}}
    public string Display {get{return editor.Text.Insert(editor.CaretOffset,ToSymbols(pending));}}
    public int Cursor {get{return editor.CaretOffset+ToSymbols(pending).Length;}}
    public int SelectionStartOffset {get{return pending.Length>0?Cursor:editor.SelectionStartOffset;}}
    public int SelectionEndOffset {get{return pending.Length>0?Cursor:editor.SelectionEndOffset;}}
    public int SelectionStart {get{return editor.SelectionStart;}}
    public int SelectionLength {get{return editor.SelectionLength;}}

    static string ToSymbols(string code)
    {
        const string keys="1qaz2wsxedcrfv5tgbyhnujm8ik,9ol.0p;/-6347";
        const string symbols="ㄅㄆㄇㄈㄉㄊㄋㄌㄍㄎㄏㄐㄑㄒㄓㄔㄕㄖㄗㄘㄙㄧㄨㄩㄚㄛㄜㄝㄞㄟㄠㄡㄢㄣㄤㄥㄦˊˇˋ˙";
        return string.Concat(code.Select(c=>{int i=keys.IndexOf(c);return i<0?"":symbols[i].ToString();}));
    }
    static bool HasTone(string code)
    {return code.Length>0 && "6347".Contains(code[code.Length-1]);}

    public bool Type(char key)
    {
        if(choosing)CloseCandidates();
        if(HasTone(pending) && !Finish())return false;
        if("1qaz2wsxedcrfv5tgbyhnujm8ik,9ol.0p;/-6347".IndexOf(key)<0)return false;
        if(pending.Length==0 && "6347".IndexOf(key)>=0)return false;
        if(pending.Length>=4)return false;
        pending+=key;
        if(HasTone(pending))Finish();
        return true;
    }

    public bool Finish()
    {
        if(pending.Length==0)return true;
        var words=singleLookup(pending);
        if(words==null || words.Count==0)return false;
        editor.Insert(pending,words[0]);
        pending="";
        if(!manuallyChosen && editor.Caret==editor.Count && editor.Count>1)
        {
            var whole=phraseLookup(editor.AllCodes);
            if(whole!=null && whole.Count>0)
            {
                editor.SelectAll();
                editor.ReplaceSelection(whole[0]);
            }
        }
        return true;
    }

    public bool Move(int delta,bool extend)
    {
        if(!Finish())return false;
        CloseCandidates();
        editor.Move(delta,extend);
        return true;
    }
    public bool Home(bool extend)
    {
        if(!Finish())return false;
        CloseCandidates();editor.Home(extend);return true;
    }
    public bool End(bool extend)
    {
        if(!Finish())return false;
        CloseCandidates();editor.End(extend);return true;
    }
    public bool Backspace()
    {
        CloseCandidates();
        if(pending.Length>0){pending=pending.Substring(0,pending.Length-1);return true;}
        return editor.DeleteBack();
    }
    public bool Delete()
    {
        CloseCandidates();
        if(pending.Length>0){pending="";return true;}
        return editor.DeleteForward();
    }

    public bool ShowCandidates(bool allWhenAtEnd)
    {
        if(!Finish())return false;
        if(editor.Count==0)return false;
        if(allWhenAtEnd && editor.SelectionLength==0 && editor.Caret==editor.Count)editor.SelectAll();
        candidates=phraseLookup(editor.SelectedCodes());
        choosing=candidates!=null && candidates.Count>0;
        return choosing;
    }
    public bool Choose(int index)
    {
        if(!choosing || index<0 || index>=candidates.Count)return false;
        bool changed=editor.ReplaceSelection(candidates[index]);
        if(changed)manuallyChosen=true;
        CloseCandidates();
        return changed;
    }
    public void CloseCandidates(){choosing=false;candidates=new List<string>();}
    public void Clear(){editor.Clear();pending="";manuallyChosen=false;CloseCandidates();}
}
