using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;

// Test-only loopback link. Accept packets solely from our two local test clients.
public sealed class LoopbackDelay : IDisposable
{
    readonly Socket[] channels = new Socket[2];
    readonly IPEndPoint[] seats = { new IPEndPoint(IPAddress.Loopback,39451),new IPEndPoint(IPAddress.Loopback,39452) };
    readonly Thread worker;
    readonly int ms;
    volatile bool stop;
    public long Sent {get; private set;}
    public long TotalDelay {get;private set;}
    public string Error {get;private set;}
    [System.Runtime.InteropServices.DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint period);
    [System.Runtime.InteropServices.DllImport("winmm.dll")] static extern uint timeEndPeriod(uint period);
    public LoopbackDelay(int halfRtt)
    {
        ms=halfRtt;
        for(int i=0;i<2;i++)
        {
            channels[i]=new Socket(AddressFamily.InterNetwork,SocketType.Dgram,ProtocolType.Udp);
            channels[i].Bind(new IPEndPoint(IPAddress.Loopback,39461+i));
            // The peer process can still be starting or already closed.
            // Ignore Windows UDP port-unreachable notifications on this relay only.
            if(OperatingSystem.IsWindows())channels[i].IOControl(unchecked((int)0x9800000C),new byte[4],null);
            channels[i].Blocking=false;
        }
        worker=new Thread(Run){IsBackground=true};
        timeBeginPeriod(1);
        worker.Start();
    }
    void Run()
    {
        var clock=Stopwatch.StartNew();
        var queue=new Queue<(int target, long received, byte[] data)>();
        byte[] storage=new byte[65536];
        try
        {
            while(!stop)
            {
                for(int i=0;i<2;i++)
                {
                    for(int b=0;b<256 && channels[i].Available>0;b++)
                    {
                        EndPoint from=new IPEndPoint(IPAddress.Loopback,0);
                        int length=channels[i].ReceiveFrom(storage,ref from);
                        if(!seats[1-i].Equals(from))continue;
                        var packet=new byte[length];
                        Buffer.BlockCopy(storage,0,packet,0,length);
                        if(queue.Count>=8192)throw new InvalidOperationException("Queue depth exceeded.");
                        queue.Enqueue((i,clock.ElapsedMilliseconds,packet));
                    }
                }
                while(queue.Count>0 && clock.ElapsedMilliseconds-queue.Peek().received>=ms)
                {
                    var packet=queue.Dequeue();
                    channels[1-packet.target].SendTo(packet.data,seats[packet.target]);
                    TotalDelay+=clock.ElapsedMilliseconds-packet.received;
                    Sent++;
                }
                Thread.Sleep(1);
            }
        }
        catch(Exception ex){Error=ex.Message;}
    }
    public void Dispose()
    {
        stop=true;
        worker.Join();
        timeEndPeriod(1);
        foreach(var socket in channels) socket.Dispose();
    }
}
