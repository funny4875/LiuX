internal static class LiuSelection
{
    public static int SuffixOffset(char key){return key=='v'?1:key=='r'?2:key=='s'?3:key=='f'?4:-1;}
    // The keyboard letters remain code characters until the user requests
    // candidate selection, or until a four-key code is complete.
    public static int ShortcutIndex(int key,bool zhuyin,bool english,bool explicitChoosing,int codeLength,int page)
    {
        if(zhuyin || english || codeLength==0 || (!explicitChoosing && codeLength<4))return -1;
        int offset=key==86?1:key==82?2:key==83?3:key==70?4:-1;
        return offset<0?-1:page*10+offset;
    }
}
