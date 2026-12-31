using System;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace WorldCreation
{
    // Pump from Update only. One bounded frame per tick, no blocking reads, writes
    // or queued work crossing a play session. No listener exists before opt-in.
    public sealed class LocalMeshServer : IDisposable
    {
        readonly Socket listener;
        readonly double deadline;
        readonly IProducerStage stage;
        readonly byte[] buffer = new byte[65536];
        Socket peer;
        ProducerSession session;
        byte[] reply;
        int used, sent;
        double lastActivity, frameStarted, writeStarted;
        public int Port { get; }
        public string Status { get; private set; } = "Waiting";
        public bool Closed { get; private set; }

        readonly DraftOffer offer;
        public LocalMeshServer(IProducerStage stage, double now, DraftOffer offer = null)
        {
            this.offer = offer;
            this.stage = stage;
            lastActivity = now;
            deadline = now + 600;
            listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            try
            {
                listener.ExclusiveAddressUse = true;
                listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
                listener.Listen(1);
                listener.Blocking = false;
                Port = ((IPEndPoint)listener.LocalEndPoint).Port;
            }
            catch { listener.Dispose(); throw; }
        }

        public void Tick(double now)
        {
            if (Closed) return;
            if (now >= deadline || now-lastActivity >= 120) { Dispose(); return; }
            try
            {
                if (peer == null)
                {
                    if (!listener.Poll(0, SelectMode.SelectRead)) return;
                    peer = listener.Accept();
                    peer.Blocking = false;
                    peer.NoDelay = true;
                    session = new ProducerSession(stage, offer);
                    Status = "Connected";
                    frameStarted = now;
                }
                if (session.Expired(now)) { Drop("Stream timeout"); return; }
                if (reply != null)
                {
                    if (now-writeStarted >= 5) { Drop("Write timeout"); return; }
                    if (peer.Poll(0,SelectMode.SelectWrite))
                    {
                        int count = peer.Send(reply,sent,reply.Length-sent,SocketFlags.None);
                        if (count <= 0) { Drop("Disconnected"); return; }
                        sent += count;
                        if (sent == reply.Length) { reply = null; sent = 0; frameStarted = now; }
                    }
                    return;
                }
                if (now-frameStarted >= (used > 0 ? 5 : 30)) { Drop("Producer idle"); return; }
                if (!peer.Poll(0, SelectMode.SelectRead)) return;
                int read = peer.Receive(buffer,used,buffer.Length-used,SocketFlags.None);
                if (read == 0) { Drop("Disconnected"); return; }
                if (used == 0) frameStarted = now;
                int end = used+read;
                for (int i=used; i<end; i++)
                {
                    if (buffer[i] == 10 && i == end-1)
                    {
                        string line = Encoding.ASCII.GetString(buffer,0,i);
                        used = 0;
                        reply = Encoding.ASCII.GetBytes(session.Handle(line,now)+"\n");
                        Status = session.Status;
                        writeStarted = lastActivity = now;
                        return;
                    }
                    if (buffer[i] < 32 || buffer[i] > 126) { Drop("Invalid framing"); return; }
                }
                used = end;
                if (used == buffer.Length) Drop("Frame too large");
            }
            catch (SocketException e) when (e.SocketErrorCode == SocketError.WouldBlock) { }
            catch (SocketException) { Drop("Connection lost"); }
        }

        void Drop(string reason)
        {
            peer?.Dispose();
            peer = null;
            session?.Disconnect();
            session = null;
            reply = null;
            used = sent = 0;
            Status = reason;
        }

        public void Dispose()
        {
            if (Closed) return;
            Closed = true;
            listener.Dispose();
            Drop("Local input off");
        }
    }
}
