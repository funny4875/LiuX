using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

// Keeps uncommitted syllables separate from the document until TSF commits them.
internal sealed class CompositionEditor
{
    internal sealed class Segment
    {
        public List<string> Codes;
        public string Text;
    }

    readonly List<Segment> segments=new List<Segment>();
    public int Caret {get;private set;}
    public int Anchor {get;private set;}
    public int Count {get{return segments.Count;}}
    public string Text {get{return string.Concat(segments.Select(segment=>segment.Text));}}
    public int SelectionStart {get{return Math.Min(Caret,Anchor);}}
    public int SelectionLength {get{return Math.Abs(Caret-Anchor);}}
    public int CaretOffset {get{return segments.Take(Caret).Sum(segment=>segment.Text.Length);}}
    public int SelectionStartOffset {get{return segments.Take(SelectionStart).Sum(segment=>segment.Text.Length);}}
    public int SelectionEndOffset {get{return segments.Take(SelectionStart+SelectionLength).Sum(segment=>segment.Text.Length);}}
    public List<string> AllCodes {get{return segments.SelectMany(segment=>segment.Codes).ToList();}}
    public void Home(bool extend){Caret=0;if(!extend)Anchor=Caret;}
    public void End(bool extend){Caret=segments.Count;if(!extend)Anchor=Caret;}
    public void SelectAll(){Anchor=0;Caret=segments.Count;}

    public void Move(int delta,bool extend)
    {
        Caret=Math.Max(0,Math.Min(segments.Count,Caret+delta));
        if(!extend)Anchor=Caret;
    }

    public void Insert(string code,string text)
    {
        DeleteSelection();
        segments.Insert(Caret,new Segment{Codes=new List<string>{code},Text=text});
        Caret++;
        Anchor=Caret;
    }

    public bool DeleteBack()
    {
        if(DeleteSelection())return true;
        if(Caret==0)return false;
        segments.RemoveAt(--Caret);
        Anchor=Caret;
        return true;
    }

    public bool DeleteForward()
    {
        if(DeleteSelection())return true;
        if(Caret==segments.Count)return false;
        segments.RemoveAt(Caret);
        Anchor=Caret;
        return true;
    }

    public List<string> SelectedCodes()
    {
        int start=SelectionStart;
        int length=SelectionLength;
        if(length==0 && start<segments.Count)length=1;
        if(length==0 && start>0){start--;length=1;}
        return segments.Skip(start).Take(length).SelectMany(segment=>segment.Codes).ToList();
    }

    public bool ReplaceSelection(string text)
    {
        int start=SelectionStart;
        int length=SelectionLength;
        if(length==0 && start<segments.Count)length=1;
        if(length==0 && start>0){start--;length=1;}
        if(length==0)return false;
        var codes=segments.Skip(start).Take(length).SelectMany(segment=>segment.Codes).ToList();
        segments.RemoveRange(start,length);
        var elements=new List<string>();
        var enumerator=StringInfo.GetTextElementEnumerator(text);
        while(enumerator.MoveNext())elements.Add(enumerator.GetTextElement());
        if(elements.Count==codes.Count)
        {
            for(int i=0;i<codes.Count;i++)
                segments.Insert(start+i,new Segment{Codes=new List<string>{codes[i]},Text=elements[i]});
            Caret=start+codes.Count;
        }
        else
        {
            segments.Insert(start,new Segment{Codes=codes,Text=text});
            Caret=start+1;
        }
        Anchor=Caret;
        return true;
    }

    public void Clear(){segments.Clear();Caret=0;Anchor=0;}

    bool DeleteSelection()
    {
        if(SelectionLength==0)return false;
        int start=SelectionStart;
        segments.RemoveRange(start,SelectionLength);
        Caret=start;
        Anchor=Caret;
        return true;
    }
}
