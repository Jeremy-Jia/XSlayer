using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace XSlayer;
public sealed class VideoHost : HwndHost
{
    [DllImport("user32", CharSet=CharSet.Unicode)] private static extern nint CreateWindowEx(int ex,string cls,string name,int style,int x,int y,int w,int h,nint parent,nint menu,nint module,nint param);
    [DllImport("user32")] private static extern bool DestroyWindow(nint h);
    protected override HandleRef BuildWindowCore(HandleRef parent)
    {
        var child=CreateWindowEx(0,"static","XSlayer video",0x56000000,0,0,1,1,parent.Handle,0,0,0);
        if(child==0) throw new InvalidOperationException("无法创建视频窗口");
        return new HandleRef(this,child);
    }
    protected override void DestroyWindowCore(HandleRef window) => DestroyWindow(window.Handle);
}
