using System;
using System.Collections;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace FishSeaLive
{
    [Serializable]
    public class ChatBridgeEvent
    {
        public int seq;
        public string kind, name, userId, message, eventId, source, command;
        public float value;
    }

    [Serializable]
    public class ChatBridgeResponse
    {
        public string sessionId;
        public int lastSeq;
        public ChatBridgeEvent[] events;
    }

    public class FishSeaBridge : MonoBehaviour
    {
        private int bridgePort;
        private string loopbackBridge;
        private FishSeaGame game;
        private int lastSeq;
        private string sessionId = "";
        private readonly string gameId = Guid.NewGuid().ToString("N");
        private bool reachable;
        private float nextSnapshot;

        internal void Initialize(FishSeaGame owner)
        {
            game = owner;
            bridgePort = int.TryParse(Environment.GetEnvironmentVariable("FISH_SEA_PORT"),out int port) &&
                port >= 1024 && port <= 65535 ? port : 8778;
            loopbackBridge = "http://127.0.0.1:"+bridgePort;
        }

        private IEnumerator Start()
        {
            while (enabled && game != null)
            {
                if (!reachable) yield return ProbeLoopback();
                if (reachable) yield return Fetch();
                if (reachable && Time.realtimeSinceStartup >= nextSnapshot)
                {
                    nextSnapshot = Time.realtimeSinceStartup + .85f;
                    yield return PostSnapshot();
                }
                yield return new WaitForSecondsRealtime(reachable ? .30f : 1.5f);
            }
        }

        private IEnumerator ProbeLoopback()
        {
            // Avoid Unity's native curl error log on every poll when hosting is switched off.
            using (var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp))
            {
                socket.Blocking = false;
                try
                {
                    socket.Connect(IPAddress.Loopback,bridgePort);
                    reachable = true;
                }
                catch (SocketException error)
                {
                    if (error.SocketErrorCode != SocketError.WouldBlock &&
                        error.SocketErrorCode != SocketError.InProgress) yield break;
                }

                float until = Time.realtimeSinceStartup + .40f;
                while (!reachable && Time.realtimeSinceStartup < until)
                {
                    try
                    {
                        if (socket.Poll(0,SelectMode.SelectError)) yield break;
                        if (socket.Poll(0,SelectMode.SelectWrite))
                        {
                            reachable = (int)socket.GetSocketOption(SocketOptionLevel.Socket,SocketOptionName.Error) == 0;
                            yield break;
                        }
                    }
                    catch (SocketException) { yield break; }
                    yield return null;
                }
            }
        }

        private IEnumerator Fetch()
        {
            string url = loopbackBridge+"/events?after="+lastSeq+"&session="+sessionId+"&game="+gameId;
            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                request.timeout = 2;
                request.redirectLimit = 0;
                yield return request.SendWebRequest();
                reachable = request.result == UnityWebRequest.Result.Success;
                if (!reachable) yield break;

                ChatBridgeResponse response;
                try { response = JsonUtility.FromJson<ChatBridgeResponse>(request.downloadHandler.text); }
                catch (ArgumentException) { yield break; }
                if (response == null || string.IsNullOrEmpty(response.sessionId)) yield break;
                if (sessionId != response.sessionId)
                {
                    sessionId = response.sessionId;
                    lastSeq = 0;
                    game.BeginBridgeSession(sessionId);
                }

                if (response.events != null)
                    foreach (ChatBridgeEvent evt in response.events)
                    {
                        if (evt == null || evt.seq <= lastSeq) continue;
                        lastSeq = evt.seq;
                        game.ReceiveBridgeEvent(evt);
                    }
                lastSeq = Mathf.Max(lastSeq,response.lastSeq);
            }
        }

        private IEnumerator PostSnapshot()
        {
            byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(game.MakeSnapshot(gameId)));
            using (var request = new UnityWebRequest(loopbackBridge+"/game","POST"))
            {
                request.uploadHandler = new UploadHandlerRaw(bytes) { contentType = "application/json" };
                request.downloadHandler = new DownloadHandlerBuffer();
                request.timeout = 2;
                request.redirectLimit = 0;
                yield return request.SendWebRequest();
            }
        }
    }
}
