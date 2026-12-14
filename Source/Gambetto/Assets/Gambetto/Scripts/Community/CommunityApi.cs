using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace Gambetto.Scripts.Community
{
    [Serializable]
    public class LevelSummary
    {
        public string code;
        public string name;
        public string author;
        public int width;
        public int height;
        public double created;
        public int plays;
        public int wins;
        public int likes;
    }

    [Serializable]
    public class LevelDetails : LevelSummary
    {
        public List<string> rows;

        public LevelData ToLevelData()
        {
            var level = LevelData.FromRows(rows);
            level.name = name;
            level.author = author;
            level.code = code;
            return level;
        }
    }

    [Serializable]
    internal class LevelList
    {
        public List<LevelSummary> levels;
    }

    [Serializable]
    internal class PublishRequest
    {
        public string name;
        public string author;
        public List<string> rows;
        public bool tested;
    }

    [Serializable]
    internal class ServerReply
    {
        public string code;
        public string error;
    }

    public enum LevelSort
    {
        New,
        Top,
        Played
    }

    /// <summary>
    /// Talks to the community level server (Server/server.py). The address comes from
    /// StreamingAssets/community_server.txt, so it can be changed next to the built game without
    /// rebuilding it; when the file is missing the game uses http://localhost:8787.
    /// </summary>
    public class CommunityApi : MonoBehaviour
    {
        public const string DefaultServer = "http://localhost:8787";
        private const int TimeoutSeconds = 8;

        private static CommunityApi _instance;

        public static CommunityApi Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("CommunityApi");
                    DontDestroyOnLoad(go);
                    _instance = go.AddComponent<CommunityApi>();
                }
                return _instance;
            }
        }

        private string _serverUrl;

        public string ServerUrl
        {
            get
            {
                if (_serverUrl == null)
                    _serverUrl = ReadServerUrl();
                return _serverUrl;
            }
        }

        private static string ReadServerUrl()
        {
            try
            {
                var path = Path.Combine(Application.streamingAssetsPath, "community_server.txt");
                if (File.Exists(path))
                {
                    foreach (var line in File.ReadAllLines(path))
                    {
                        var url = line.Trim();
                        if (url.Length > 0 && !url.StartsWith("#"))
                            return url.TrimEnd('/');
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("CommunityApi: couldn't read the server address: " + e.Message);
            }
            return DefaultServer;
        }

        public void ListLevels(LevelSort sort, string query, Action<List<LevelSummary>> onDone, Action<string> onError)
        {
            var url =
                ServerUrl
                + "/api/levels?limit=50&sort="
                + sort.ToString().ToLowerInvariant()
                + "&q="
                + UnityWebRequest.EscapeURL(query ?? "");
            StartCoroutine(
                Send(
                    UnityWebRequest.Get(url),
                    json => onDone(JsonUtility.FromJson<LevelList>(json).levels ?? new List<LevelSummary>()),
                    onError
                )
            );
        }

        public void GetLevel(string code, Action<LevelData> onDone, Action<string> onError)
        {
            code = (code ?? "").Trim().ToUpperInvariant();
            StartCoroutine(
                Send(
                    UnityWebRequest.Get(ServerUrl + "/api/levels/" + UnityWebRequest.EscapeURL(code)),
                    json =>
                    {
                        LevelData level;
                        try
                        {
                            level = JsonUtility.FromJson<LevelDetails>(json).ToLevelData();
                        }
                        catch (Exception e)
                        {
                            onError("That level couldn't be read: " + e.Message);
                            return;
                        }
                        onDone(level);
                    },
                    onError
                )
            );
        }

        public void Publish(LevelData level, Action<string> onCode, Action<string> onError)
        {
            var body = new PublishRequest
            {
                name = level.name,
                author = level.author,
                rows = level.ToRows(),
                tested = CustomLevelSession.WasBeaten(level)
            };
            StartCoroutine(
                Send(PostJson("/api/levels", JsonUtility.ToJson(body)), json => onCode(JsonUtility.FromJson<ServerReply>(json).code), onError)
            );
        }

        public void CountPlay(string code) => Bump(code, "play");

        public void CountWin(string code) => Bump(code, "complete");

        public void Like(string code, Action onDone, Action<string> onError) =>
            StartCoroutine(Send(PostJson("/api/levels/" + code + "/like", "{}"), _ => onDone?.Invoke(), onError));

        private void Bump(string code, string action)
        {
            if (string.IsNullOrEmpty(code))
                return;
            // counters are best effort: a failure shouldn't bother the player
            StartCoroutine(Send(PostJson("/api/levels/" + code + "/" + action, "{}"), _ => { }, _ => { }));
        }

        private UnityWebRequest PostJson(string path, string json)
        {
            var request = new UnityWebRequest(ServerUrl + path, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)),
                downloadHandler = new DownloadHandlerBuffer()
            };
            request.SetRequestHeader("Content-Type", "application/json");
            return request;
        }

        private static IEnumerator Send(UnityWebRequest request, Action<string> onDone, Action<string> onError)
        {
            using (request)
            {
                request.timeout = TimeoutSeconds;
                yield return request.SendWebRequest();

                var text = request.downloadHandler != null ? request.downloadHandler.text : "";
                if (request.result == UnityWebRequest.Result.Success)
                {
                    onDone(text);
                    yield break;
                }

                if (request.result == UnityWebRequest.Result.ProtocolError)
                {
                    // the server explains what's wrong in {"error": "..."}
                    string message = null;
                    try
                    {
                        message = JsonUtility.FromJson<ServerReply>(text)?.error;
                    }
                    catch (Exception)
                    {
                        // not JSON: fall through to the generic message
                    }
                    onError(string.IsNullOrEmpty(message) ? "The level server answered with an error (" + request.responseCode + ")." : Capitalize(message) + ".");
                }
                else
                {
                    onError("Couldn't reach the level server. Check your connection and try again.");
                }
            }
        }

        private static string Capitalize(string s) =>
            string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
    }
}
