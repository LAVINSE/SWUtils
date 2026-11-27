using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

#if UNITY_ANDROID && SW_GOOGLEPLAY_ENABLE && !UNITY_EDITOR
using GooglePlayGames;
using GooglePlayGames.BasicApi;
using GooglePlayGames.BasicApi.SavedGame;
#endif

#if UNITY_IOS && SW_ICLOUD_ENABLE && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

#if (UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX || UNITY_STANDALONE_LINUX) && SW_STEAMWORKS_NET && !UNITY_EDITOR
using Steamworks;
#endif

using SW.Util;

namespace SW.Data
{
    /// <summary>
    /// 플랫폼별 클라우드 저장소를 하나의 인터페이스로 제공합니다.
    /// </summary>
    /// <remarks>
    /// 지원되는 플랫폼 서비스가 없거나 에디터에서 실행 중이면 로컬 플레이어 설정 저장소를 사용합니다.
    /// </remarks>
    public static class SWCloud
    {
        #region 필드
        /// <summary>기본 저장 슬롯 이름.</summary>
        public const string DefaultSaveName = SWSaveSlot.Default;
        /// <summary>로컬 폴백 PlayerPrefs 키 접두사.</summary>
        private const string LocalFallbackKey = "SwUtilsCloud_Local";
        /// <summary>초기화 완료 여부.</summary>
        private static bool isInitialized;
        /// <summary>인증 완료 여부.</summary>
        private static bool isAuthenticated;
#if UNITY_ANDROID && SW_GOOGLEPLAY_ENABLE && !UNITY_EDITOR
        /// <summary>Google Play Games 플랫폼을 켰는지 여부.</summary>
        private static bool isPlayGamesActivated;
#endif

        /// <summary>
        /// 편집기에서 로컬 대체 저장을 실제 클라우드처럼 다룹니다. SWSaveDataManager의 클라우드 비교·충돌 흐름을 편집기에서 확인할 때만 켭니다.
        /// 빌드에서는 무시합니다.
        /// </summary>
        public static bool SimulateCloudInEditor;

        /// <summary>편집기 클라우드 흉내에서 쓰는 계정 ID입니다. 계정 변경 상황을 확인할 때 바꿉니다.</summary>
        public static string SimulatedAccountId = "editor";
        #endregion // 필드

        #region 프로퍼티
        /// <summary>초기화 여부.</summary>
        public static bool IsInitialized => isInitialized;

        /// <summary>인증 여부.</summary>
        public static bool IsAuthenticated => isAuthenticated;

        /// <summary>현재 플랫폼에서 클라우드를 사용 가능한지 여부.</summary>
        public static bool IsAvailable
        {
            get
            {
#if UNITY_ANDROID && SW_GOOGLEPLAY_ENABLE && !UNITY_EDITOR
                return isAuthenticated;
#elif UNITY_IOS && SW_ICLOUD_ENABLE && !UNITY_EDITOR
                return true;
#elif (UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX || UNITY_STANDALONE_LINUX) && SW_STEAMWORKS_NET && !UNITY_EDITOR
                return SteamManager.Initialized;
#else
                return Application.isEditor && SimulateCloudInEditor;
#endif
            }
        }

        /// <summary>
        /// 로그인한 클라우드 계정 ID입니다. 알 수 없거나 로그인 전이면 빈 문자열입니다.
        /// SWSaveDataManager가 다른 계정의 저장을 섞지 않도록 비교할 때 씁니다.
        /// </summary>
        public static string AccountId
        {
            get
            {
#if UNITY_ANDROID && SW_GOOGLEPLAY_ENABLE && !UNITY_EDITOR
                return isAuthenticated ? PlayGamesPlatform.Instance.GetUserId() ?? string.Empty : string.Empty;
#elif UNITY_IOS && SW_ICLOUD_ENABLE && !UNITY_EDITOR
                return string.Empty;
#elif (UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX || UNITY_STANDALONE_LINUX) && SW_STEAMWORKS_NET && !UNITY_EDITOR
                return SteamManager.Initialized ? SteamUser.GetSteamID().ToString() : string.Empty;
#else
                return IsAvailable ? SimulatedAccountId ?? string.Empty : string.Empty;
#endif
            }
        }

        /// <summary>현재 사용 중인 클라우드 종류 이름.</summary>
        public static string ProviderName
        {
            get
            {
#if UNITY_ANDROID && SW_GOOGLEPLAY_ENABLE && !UNITY_EDITOR
                return "Google Play Games";
#elif UNITY_IOS && SW_ICLOUD_ENABLE && !UNITY_EDITOR
                return "iCloud";
#elif (UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX || UNITY_STANDALONE_LINUX) && SW_STEAMWORKS_NET && !UNITY_EDITOR
                return "Steam Cloud";
#else
                return IsAvailable ? "Editor Simulation" : "Local Fallback";
#endif
            }
        }
        #endregion // 프로퍼티

        #region 이벤트
        /// <summary>
        /// 로그인 상태가 바뀌었을 때 알립니다(Init의 자동 로그인, SignIn의 수동 로그인). 값은 새 로그인 상태입니다.
        /// 게임은 이때 설정 화면의 연결 표시를 바꾸거나 LoadAll로 클라우드와 다시 맞춥니다.
        /// </summary>
        public static event Action<bool> AuthenticationChanged;
        #endregion // 이벤트

        #region iOS 네이티브 바인딩
#if UNITY_IOS && SW_ICLOUD_ENABLE && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern string _GetiCloudData(string key);

        [DllImport("__Internal")]
        private static extern bool _SetiCloudData(string key, string value);

        [DllImport("__Internal")]
        private static extern void _ForceSynciCloudData();

        /// <summary>
        /// iCloud에서 Base64로 디코딩된 문자열을 가져옵니다.
        /// </summary>
        /// <param name="key">저장 키</param>
        /// <returns>디코딩된 문자열. 실패 시 빈 문자열</returns>
        private static string iCloudGet(string key)
        {
            string raw = _GetiCloudData(key);
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            try
            {
                return Encoding.UTF8.GetString(Convert.FromBase64String(raw));
            }
            catch (Exception exception)
            {
                SWLog.LogError($"[SWCloud] iCloud Base64 디코딩 실패: {exception.Message}");
                return string.Empty;
            }
        }

        /// <summary>
        /// iCloud에 Base64로 인코딩하여 저장합니다.
        /// </summary>
        /// <param name="key">저장 키</param>
        /// <param name="value">저장할 값</param>
        /// <returns>저장 성공 여부</returns>
        private static bool iCloudSet(string key, string value)
        {
            try
            {
                string encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(value));
                return _SetiCloudData(key, encoded);
            }
            catch (Exception exception)
            {
                SWLog.LogError($"[SWCloud] iCloud Base64 인코딩 실패: {exception.Message}");
                return false;
            }
        }
#endif
        #endregion // iOS 네이티브 바인딩

        #region 초기화
        /// <summary>
        /// 클라우드 시스템을 초기화하고 인증을 시도합니다. (콜백)
        /// </summary>
        /// <param name="onComplete">완료 콜백 (성공 여부)</param>
        public static void Init(Action<bool> onComplete = null)
        {
            if (isInitialized)
            {
                onComplete?.Invoke(isAuthenticated);
                return;
            }

#if UNITY_ANDROID && SW_GOOGLEPLAY_ENABLE && !UNITY_EDITOR
            ActivatePlayGames();
            PlayGamesPlatform.Instance.Authenticate((status) =>
            {
                isInitialized = true;
                SWLog.Log($"[SWCloud] GPGS 인증 결과: {status}");
                SetAuthenticated(status == SignInStatus.Success);
                onComplete?.Invoke(isAuthenticated);
            });
#elif UNITY_IOS && SW_ICLOUD_ENABLE && !UNITY_EDITOR
            _ForceSynciCloudData();
            isInitialized = true;
            SetAuthenticated(true);
            SWLog.Log("[SWCloud] iCloud 초기화 완료");
            onComplete?.Invoke(true);
#elif (UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX || UNITY_STANDALONE_LINUX) && SW_STEAMWORKS_NET && !UNITY_EDITOR
            isInitialized = true;
            SetAuthenticated(SteamManager.Initialized);
            SWLog.Log($"[SWCloud] Steam 초기화 상태: {isAuthenticated}");
            onComplete?.Invoke(isAuthenticated);
#else
            isInitialized = true;
            isAuthenticated = false;
            SWLog.LogWarning("[SWCloud] 활성화된 클라우드 SDK가 없어 로컬 fallback을 사용합니다.");
            onComplete?.Invoke(false);
#endif
        }

        /// <summary>
        /// 클라우드 시스템을 초기화하고 인증을 시도합니다. (비동기)
        /// </summary>
        /// <returns>성공 여부</returns>
        public static Task<bool> InitAsync()
        {
            var taskCompletionSource = new TaskCompletionSource<bool>();
            Init(success => taskCompletionSource.SetResult(success));
            return taskCompletionSource.Task;
        }

        /// <summary>
        /// 플레이어가 직접 로그인을 요청했을 때(설정의 로그인 버튼 등) 로그인 창을 띄웁니다. (콜백)
        /// Google Play Games에서는 Init의 자동 로그인이 실패했거나 아직 Init 전이어도 다시 시도할 수 있습니다.
        /// 이미 로그인했으면 창 없이 바로 true입니다. 다른 플랫폼은 Init 결과를 그대로 돌려줍니다.
        /// </summary>
        /// <param name="onComplete">완료 콜백 (로그인 여부)</param>
        public static void SignIn(Action<bool> onComplete = null)
        {
#if UNITY_ANDROID && SW_GOOGLEPLAY_ENABLE && !UNITY_EDITOR
            if (isAuthenticated)
            {
                onComplete?.Invoke(true);
                return;
            }

            ActivatePlayGames();
            PlayGamesPlatform.Instance.ManuallyAuthenticate((status) =>
            {
                isInitialized = true;
                SWLog.Log($"[SWCloud] GPGS 수동 로그인 결과: {status}");
                SetAuthenticated(status == SignInStatus.Success);
                onComplete?.Invoke(isAuthenticated);
            });
#else
            Init(_ => onComplete?.Invoke(IsAvailable));
#endif
        }

        /// <summary>
        /// 플레이어가 직접 로그인을 요청했을 때 로그인 창을 띄웁니다. (비동기)
        /// </summary>
        /// <returns>로그인 여부</returns>
        public static Task<bool> SignInAsync()
        {
            var taskCompletionSource = new TaskCompletionSource<bool>();
            SignIn(success => taskCompletionSource.SetResult(success));
            return taskCompletionSource.Task;
        }

        /// <summary>로그인 상태를 바꾸고, 값이 달라졌으면 AuthenticationChanged로 알립니다.</summary>
        /// <param name="authenticated">새 로그인 상태</param>
        private static void SetAuthenticated(bool authenticated)
        {
            if (isAuthenticated == authenticated)
            {
                return;
            }

            isAuthenticated = authenticated;
            AuthenticationChanged?.Invoke(authenticated);
        }

#if UNITY_ANDROID && SW_GOOGLEPLAY_ENABLE && !UNITY_EDITOR
        /// <summary>Google Play Games 플랫폼을 한 번만 켭니다. Init과 SignIn 중 먼저 부른 쪽에서 켭니다.</summary>
        private static void ActivatePlayGames()
        {
            if (isPlayGamesActivated)
            {
                return;
            }

            PlayGamesPlatform.Activate();
            isPlayGamesActivated = true;
        }
#endif
        #endregion // 초기화

        #region 저장
        /// <summary>
        /// JSON 문자열을 클라우드에 저장합니다. (콜백)
        /// </summary>
        /// <param name="json">저장할 JSON 문자열</param>
        /// <param name="onComplete">완료 콜백 (성공 여부)</param>
        /// <param name="saveName">저장 슬롯 이름</param>
        public static void Save(string json, Action<bool> onComplete = null, string saveName = DefaultSaveName)
        {
            saveName = NormalizeSaveName(saveName);

            if (string.IsNullOrEmpty(json))
            {
                SWLog.LogError("[SWCloud] 저장 실패: JSON 문자열이 비어 있습니다.");
                onComplete?.Invoke(false);
                return;
            }

            SWLog.Log($"[SWCloud] 저장 시작 (길이: {json.Length}, 제공자: {ProviderName})");

#if UNITY_ANDROID && SW_GOOGLEPLAY_ENABLE && !UNITY_EDITOR
            if (!isAuthenticated)
            {
                SWLog.LogWarning("[SWCloud] GPGS 인증이 없어 로컬에만 저장합니다.");
                SaveLocalAndComplete(json, saveName, onComplete, false);
                return;
            }

            PlayGamesPlatform.Instance.SavedGame.OpenWithAutomaticConflictResolution(
                saveName,
                DataSource.ReadCacheOrNetwork,
                ConflictResolutionStrategy.UseMostRecentlySaved,
                (status, metadata) =>
                {
                    if (status != SavedGameRequestStatus.Success)
                    {
                        SWLog.LogError($"[SWCloud] GPGS 저장 데이터 열기 실패: {status}");
                        SaveLocalAndComplete(json, saveName, onComplete, false);
                        return;
                    }

                    var update = new SavedGameMetadataUpdate.Builder()
                        .WithUpdatedDescription($"Saved at {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}")
                        .Build();

                    byte[] data = Encoding.UTF8.GetBytes(json);
                    PlayGamesPlatform.Instance.SavedGame.CommitUpdate(metadata, update, data, (commitStatus, _) =>
                    {
                        bool success = commitStatus == SavedGameRequestStatus.Success;
                        SWLog.Log($"[SWCloud] GPGS 저장 커밋 결과: {commitStatus}");
                        SaveLocalAndComplete(json, saveName, onComplete, success);
                    });
                });
#elif UNITY_IOS && SW_ICLOUD_ENABLE && !UNITY_EDITOR
            try
            {
                bool result = iCloudSet(saveName, json);
                _ForceSynciCloudData();
                SWLog.Log($"[SWCloud] iCloud 저장 결과: {result}");
                SaveLocalAndComplete(json, saveName, onComplete, result);
            }
            catch (Exception exception)
            {
                SWLog.LogError($"[SWCloud] iCloud 저장 실패: {exception.Message}");
                SaveLocalAndComplete(json, saveName, onComplete, false);
            }
#elif (UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX || UNITY_STANDALONE_LINUX) && SW_STEAMWORKS_NET && !UNITY_EDITOR
            if (!SteamManager.Initialized)
            {
                SWLog.LogWarning("[SWCloud] Steam이 초기화되지 않아 로컬에만 저장합니다.");
                SaveLocalAndComplete(json, saveName, onComplete, false);
                return;
            }

            try
            {
                byte[] data = Encoding.UTF8.GetBytes(json);
                string fileName = saveName + ".json";
                bool result = SteamRemoteStorage.FileWrite(fileName, data, data.Length);
                SWLog.Log($"[SWCloud] Steam 저장 결과: {result}");
                SaveLocalAndComplete(json, saveName, onComplete, result);
            }
            catch (Exception exception)
            {
                SWLog.LogError($"[SWCloud] Steam 저장 실패: {exception.Message}");
                SaveLocalAndComplete(json, saveName, onComplete, false);
            }
#else
            if (IsAvailable)
            {
                onComplete?.Invoke(WriteSimulatedCloud(saveName, json));
                return;
            }

            SWLog.Log("[SWCloud] 로컬 fallback 저장");
            SaveLocalAndComplete(json, saveName, onComplete, true);
#endif
        }

        /// <summary>
        /// JSON 문자열을 클라우드에 저장합니다. (비동기)
        /// </summary>
        /// <param name="json">저장할 JSON 문자열</param>
        /// <param name="saveName">저장 슬롯 이름</param>
        /// <returns>성공 여부</returns>
        public static Task<bool> SaveAsync(string json, string saveName = DefaultSaveName)
        {
            var taskCompletionSource = new TaskCompletionSource<bool>();
            Save(json, success => taskCompletionSource.SetResult(success), saveName);
            return taskCompletionSource.Task;
        }
        #endregion // 저장

        #region 로드
        /// <summary>
        /// 클라우드에서 JSON 문자열을 로드합니다. (콜백)
        /// </summary>
        /// <param name="onComplete">완료 콜백 (성공 여부, JSON 문자열)</param>
        /// <param name="saveName">저장 슬롯 이름</param>
        public static void Load(Action<bool, string> onComplete, string saveName = DefaultSaveName)
        {
            LoadCore(onComplete, saveName, true);
        }

        /// <summary>
        /// 실제 클라우드에서만 읽습니다. 클라우드를 쓸 수 없거나 읽지 못하면 로컬 대체 저장 대신 (false, null)을 돌려줍니다.
        /// SWSaveDataManager가 마지막으로 올린 사본(로컬 대체 저장)을 최신 클라우드로 착각하지 않도록 씁니다.
        /// </summary>
        /// <param name="onComplete">완료 콜백 (성공 여부, JSON 문자열)</param>
        /// <param name="saveName">저장 슬롯 이름</param>
        internal static void LoadRemote(Action<bool, string> onComplete, string saveName = DefaultSaveName)
        {
            LoadCore(onComplete, saveName, false);
        }

        /// <summary>
        /// 클라우드에서 읽습니다. allowFallback이면 실패할 때 로컬 대체 저장을 돌려주고, 아니면 (false, null)입니다.
        /// </summary>
        private static void LoadCore(Action<bool, string> onComplete, string saveName, bool allowFallback)
        {
            saveName = NormalizeSaveName(saveName);
            SWLog.Log($"[SWCloud] 로드 시작 (제공자: {ProviderName})");

#if UNITY_ANDROID && SW_GOOGLEPLAY_ENABLE && !UNITY_EDITOR
            if (!isAuthenticated)
            {
                SWLog.LogWarning("[SWCloud] GPGS 인증이 없어 로컬에서만 로드합니다.");
                LoadLocalAndComplete(saveName, onComplete, allowFallback);
                return;
            }

            PlayGamesPlatform.Instance.SavedGame.OpenWithAutomaticConflictResolution(
                saveName,
                DataSource.ReadCacheOrNetwork,
                ConflictResolutionStrategy.UseMostRecentlySaved,
                (status, metadata) =>
                {
                    if (status != SavedGameRequestStatus.Success)
                    {
                        SWLog.LogError($"[SWCloud] GPGS 저장 데이터 열기 실패: {status}");
                        LoadLocalAndComplete(saveName, onComplete, allowFallback);
                        return;
                    }

                    PlayGamesPlatform.Instance.SavedGame.ReadBinaryData(metadata, (readStatus, data) =>
                    {
                        if (readStatus != SavedGameRequestStatus.Success || data == null || data.Length == 0)
                        {
                            SWLog.LogWarning($"[SWCloud] GPGS 읽기 결과가 비어 있습니다: {readStatus}");
                            LoadLocalAndComplete(saveName, onComplete, allowFallback);
                            return;
                        }

                        string json = Encoding.UTF8.GetString(data);
                        SWLog.Log($"[SWCloud] GPGS 로드 성공 (길이: {json.Length})");
                        CacheLocalAndComplete(json, saveName, onComplete, true);
                    });
                });
#elif UNITY_IOS && SW_ICLOUD_ENABLE && !UNITY_EDITOR
            try
            {
                _ForceSynciCloudData();
                string json = iCloudGet(saveName);
                if (string.IsNullOrEmpty(json))
                {
                    SWLog.LogWarning("[SWCloud] iCloud 데이터가 비어 있어 로컬 fallback으로 로드합니다.");
                    LoadLocalAndComplete(saveName, onComplete, allowFallback);
                }
                else
                {
                    SWLog.Log($"[SWCloud] iCloud 로드 성공 (길이: {json.Length})");
                    CacheLocalAndComplete(json, saveName, onComplete, true);
                }
            }
            catch (Exception exception)
            {
                SWLog.LogError($"[SWCloud] iCloud 로드 실패: {exception.Message}");
                LoadLocalAndComplete(saveName, onComplete, allowFallback);
            }
#elif (UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX || UNITY_STANDALONE_LINUX) && SW_STEAMWORKS_NET && !UNITY_EDITOR
            if (!SteamManager.Initialized)
            {
                SWLog.LogWarning("[SWCloud] Steam이 초기화되지 않아 로컬에서만 로드합니다.");
                LoadLocalAndComplete(saveName, onComplete, allowFallback);
                return;
            }

            try
            {
                string fileName = saveName + ".json";
                if (!SteamRemoteStorage.FileExists(fileName))
                {
                    SWLog.LogWarning("[SWCloud] Steam 파일을 찾을 수 없어 로컬 fallback으로 로드합니다.");
                    LoadLocalAndComplete(saveName, onComplete, allowFallback);
                    return;
                }

                int size = SteamRemoteStorage.GetFileSize(fileName);
                byte[] data = new byte[size];
                int read = SteamRemoteStorage.FileRead(fileName, data, size);

                if (read <= 0)
                {
                    SWLog.LogWarning("[SWCloud] Steam 읽기 결과가 비어 있어 로컬 fallback으로 로드합니다.");
                    LoadLocalAndComplete(saveName, onComplete, allowFallback);
                    return;
                }

                // FIX: read 바이트 수만큼만 디코딩 (read < size일 수 있음)
                string json = Encoding.UTF8.GetString(data, 0, read);
                SWLog.Log($"[SWCloud] Steam 로드 성공 (길이: {json.Length})");
                CacheLocalAndComplete(json, saveName, onComplete, true);
            }
            catch (Exception exception)
            {
                SWLog.LogError($"[SWCloud] Steam 로드 실패: {exception.Message}");
                LoadLocalAndComplete(saveName, onComplete, allowFallback);
            }
#else
            if (IsAvailable)
            {
                string simulated = ReadSimulatedCloud(saveName);
                onComplete?.Invoke(!string.IsNullOrEmpty(simulated), simulated);
                return;
            }

            LoadLocalAndComplete(saveName, onComplete, allowFallback);
#endif
        }

        /// <summary>
        /// 클라우드에서 JSON 문자열을 로드합니다. (비동기)
        /// </summary>
        /// <param name="saveName">저장 슬롯 이름</param>
        /// <returns>(성공 여부, JSON 문자열) 튜플</returns>
        public static Task<(bool success, string json)> LoadAsync(string saveName = DefaultSaveName)
        {
            var taskCompletionSource = new TaskCompletionSource<(bool, string)>();
            Load((success, json) => taskCompletionSource.SetResult((success, json)), saveName);
            return taskCompletionSource.Task;
        }
        #endregion // 로드

        #region 삭제
        /// <summary>
        /// 클라우드에서 저장 데이터를 삭제합니다. (콜백)
        /// </summary>
        /// <param name="onComplete">완료 콜백 (성공 여부)</param>
        /// <param name="saveName">저장 슬롯 이름</param>
        public static void Delete(Action<bool> onComplete = null, string saveName = DefaultSaveName)
        {
            saveName = NormalizeSaveName(saveName);
            SWLog.Log($"[SWCloud] 삭제 시작 (제공자: {ProviderName})");

#if UNITY_ANDROID && SW_GOOGLEPLAY_ENABLE && !UNITY_EDITOR
            if (!isAuthenticated)
            {
                DeleteLocal(saveName);
                onComplete?.Invoke(false);
                return;
            }

            PlayGamesPlatform.Instance.SavedGame.OpenWithAutomaticConflictResolution(
                saveName,
                DataSource.ReadCacheOrNetwork,
                ConflictResolutionStrategy.UseMostRecentlySaved,
                (status, metadata) =>
                {
                    if (status == SavedGameRequestStatus.Success)
                    {
                        PlayGamesPlatform.Instance.SavedGame.Delete(metadata);
                        DeleteLocal(saveName);
                        SWLog.Log("[SWCloud] GPGS 삭제 성공");
                        onComplete?.Invoke(true);
                    }
                    else
                    {
                        SWLog.LogError($"[SWCloud] GPGS 삭제 실패: {status}");
                        onComplete?.Invoke(false);
                    }
                });
#elif UNITY_IOS && SW_ICLOUD_ENABLE && !UNITY_EDITOR
            try
            {
                bool result = iCloudSet(saveName, string.Empty);
                _ForceSynciCloudData();
                DeleteLocal(saveName);
                SWLog.Log($"[SWCloud] iCloud 삭제 결과: {result}");
                onComplete?.Invoke(result);
            }
            catch (Exception exception)
            {
                SWLog.LogError($"[SWCloud] iCloud 삭제 실패: {exception.Message}");
                onComplete?.Invoke(false);
            }
#elif (UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX || UNITY_STANDALONE_LINUX) && SW_STEAMWORKS_NET && !UNITY_EDITOR
            try
            {
                string fileName = saveName + ".json";
                bool result = SteamRemoteStorage.FileExists(fileName)
                    && SteamRemoteStorage.FileDelete(fileName);
                DeleteLocal(saveName);
                SWLog.Log($"[SWCloud] Steam 삭제 결과: {result}");
                onComplete?.Invoke(result);
            }
            catch (Exception exception)
            {
                SWLog.LogError($"[SWCloud] Steam 삭제 실패: {exception.Message}");
                onComplete?.Invoke(false);
            }
#else
            if (IsAvailable)
            {
                DeleteSimulatedCloud(saveName);
            }

            DeleteLocal(saveName);
            SWLog.Log("[SWCloud] 로컬 fallback 삭제");
            onComplete?.Invoke(true);
#endif
        }

        /// <summary>
        /// 클라우드에서 저장 데이터를 삭제합니다. (비동기)
        /// </summary>
        /// <param name="saveName">저장 슬롯 이름</param>
        /// <returns>성공 여부</returns>
        public static Task<bool> DeleteAsync(string saveName = DefaultSaveName)
        {
            var taskCompletionSource = new TaskCompletionSource<bool>();
            Delete(success => taskCompletionSource.SetResult(success), saveName);
            return taskCompletionSource.Task;
        }
        #endregion // 삭제

        #region JSON Helper
        /// <summary>
        /// 객체를 JSON으로 직렬화하여 클라우드에 저장합니다. (콜백)
        /// </summary>
        public static void SaveJson<T>(T data, Action<bool> onComplete = null, string saveName = DefaultSaveName)
        {
            if (data == null)
            {
                SWLog.LogError("[SWCloud] SaveJson 실패: data가 null입니다.");
                onComplete?.Invoke(false);
                return;
            }

            Save(JsonUtility.ToJson(data), onComplete, saveName);
        }

        /// <summary>
        /// 객체를 JSON으로 직렬화하여 클라우드에 저장합니다. (비동기)
        /// </summary>
        public static Task<bool> SaveJsonAsync<T>(T data, string saveName = DefaultSaveName)
        {
            if (data == null)
            {
                SWLog.LogError("[SWCloud] SaveJsonAsync 실패: data가 null입니다.");
                return Task.FromResult(false);
            }

            return SaveAsync(JsonUtility.ToJson(data), saveName);
        }

        /// <summary>
        /// 클라우드에서 JSON을 로드하여 객체로 역직렬화합니다. (콜백)
        /// </summary>
        public static void LoadJson<T>(Action<bool, T> onComplete, string saveName = DefaultSaveName) where T : class
        {
            Load((success, json) =>
            {
                if (!success || string.IsNullOrEmpty(json))
                {
                    onComplete?.Invoke(false, default);
                    return;
                }

                try
                {
                    T data = JsonUtility.FromJson<T>(json);
                    onComplete?.Invoke(data != null, data);
                }
                catch (Exception exception)
                {
                    SWLog.LogError($"[SWCloud] LoadJson 실패: {exception.Message}");
                    onComplete?.Invoke(false, default);
                }
            }, saveName);
        }

        /// <summary>
        /// 클라우드에서 JSON을 로드하여 객체로 역직렬화합니다. (비동기)
        /// </summary>
        public static async Task<(bool success, T data)> LoadJsonAsync<T>(string saveName = DefaultSaveName) where T : class
        {
            var (success, json) = await LoadAsync(saveName);
            if (!success || string.IsNullOrEmpty(json)) return (false, default);

            try
            {
                T data = JsonUtility.FromJson<T>(json);
                return (data != null, data);
            }
            catch (Exception exception)
            {
                SWLog.LogError($"[SWCloud] LoadJsonAsync 실패: {exception.Message}");
                return (false, default);
            }
        }
        #endregion // JSON Helper

        #region 편집기 클라우드 흉내
        /// <summary>편집기 클라우드 흉내 파일 경로입니다. 저장 파일과 섞이지 않게 따로 둡니다.</summary>
        private static string SimulatedCloudPath(string saveName)
        {
            return Path.Combine(Application.persistentDataPath, "SaveData", "EditorCloud", saveName + ".json");
        }

        /// <summary>편집기 클라우드 흉내 파일에 씁니다.</summary>
        private static bool WriteSimulatedCloud(string saveName, string json)
        {
            try
            {
                string path = SimulatedCloudPath(saveName);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, json);
                SWLog.Log($"[SWCloud] 편집기 클라우드 흉내 저장 (길이: {json.Length})");
                return true;
            }
            catch (Exception exception)
            {
                SWLog.LogError($"[SWCloud] 편집기 클라우드 흉내 저장 실패: {exception.Message}");
                return false;
            }
        }

        /// <summary>편집기 클라우드 흉내 파일을 읽습니다. 없으면 null입니다.</summary>
        private static string ReadSimulatedCloud(string saveName)
        {
            string path = SimulatedCloudPath(saveName);
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }

        /// <summary>편집기 클라우드 흉내 파일을 지웁니다.</summary>
        private static void DeleteSimulatedCloud(string saveName)
        {
            string path = SimulatedCloudPath(saveName);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        #endregion // 편집기 클라우드 흉내

        #region 로컬 폴백
        /// <summary>
        /// 비어 있거나 공백인 저장 이름을 기본값으로 정규화합니다.
        /// </summary>
        /// <param name="saveName">저장 이름</param>
        /// <returns>정규화된 저장 이름</returns>
        private static string NormalizeSaveName(string saveName)
        {
            return string.IsNullOrWhiteSpace(saveName) ? DefaultSaveName : saveName.Trim();
        }

        /// <summary>
        /// 로컬에 저장하고 Action&lt;bool&gt; 콜백을 호출합니다.
        /// </summary>
        private static void SaveLocalAndComplete(string json, string saveName, Action<bool> onComplete, bool success)
        {
            SaveLocal(json, saveName);
            onComplete?.Invoke(success);
        }

        /// <summary>
        /// 클라우드 로드 성공 시 로컬 캐시를 갱신하고 Action&lt;bool, string&gt; 콜백을 호출합니다.
        /// </summary>
        private static void CacheLocalAndComplete(string json, string saveName, Action<bool, string> onComplete, bool success)
        {
            SaveLocal(json, saveName);
            onComplete?.Invoke(success, json);
        }

        /// <summary>
        /// 로컬 PlayerPrefs에서 폴백 로드한 뒤 콜백을 호출합니다.
        /// </summary>
        private static void LoadLocalAndComplete(string saveName, Action<bool, string> onComplete, bool allowFallback)
        {
            if (!allowFallback)
            {
                SWLog.Log("[SWCloud] 클라우드에서 읽지 못했습니다. 로컬 대체 저장은 쓰지 않습니다.");
                onComplete?.Invoke(false, null);
                return;
            }

            string local = LoadLocal(saveName);
            SWLog.Log($"[SWCloud] 로컬 fallback 로드 (길이: {local?.Length ?? 0})");
            onComplete?.Invoke(!string.IsNullOrEmpty(local), local);
        }

        /// <summary>
        /// 로컬 PlayerPrefs에 fallback 데이터를 저장합니다.
        /// </summary>
        /// <param name="json">저장할 JSON 문자열</param>
        /// <param name="saveName">저장 이름</param>
        private static void SaveLocal(string json, string saveName)
        {
            SWPlayerPrefs.SetString($"{LocalFallbackKey}_{saveName}", json, saveName);
            SWPlayerPrefs.Save();
        }

        /// <summary>
        /// 로컬 PlayerPrefs에서 폴백 로드합니다.
        /// </summary>
        /// <param name="saveName">저장 슬롯 이름</param>
        /// <returns>저장된 JSON 문자열</returns>
        private static string LoadLocal(string saveName)
        {
            string key = $"{LocalFallbackKey}_{saveName}";
            string local = SWPlayerPrefs.GetString(key, null, saveName);
            if (local != null) return local;

            // 이전 버전은 요청 이름과 별개로 현재 선택한 슬롯에 캐시를 기록했습니다.
            string legacy = SWPlayerPrefs.GetString(key, null)
                ?? SWPlayerPrefs.GetString(key, null, SWSaveSlot.Default);
            if (legacy == null) return string.Empty;
            SaveLocal(legacy, saveName);
            return legacy;
        }

        /// <summary>
        /// 로컬 폴백 데이터를 삭제합니다.
        /// </summary>
        /// <param name="saveName">저장 슬롯 이름</param>
        private static void DeleteLocal(string saveName)
        {
            // 삭제 표시를 남겨 다른 슬롯의 이전 캐시가 다시 복원되지 않도록 합니다.
            SWPlayerPrefs.SetString($"{LocalFallbackKey}_{saveName}", string.Empty, saveName);
            SWPlayerPrefs.Save();
        }
        #endregion // 로컬 폴백

        #region SWPlayerPrefs 통합
        /// <summary>
        /// SWPlayerPrefs의 모든 데이터를 클라우드에 백업합니다. (콜백)
        /// </summary>
        /// <param name="onComplete">완료 콜백 (성공 여부)</param>
        /// <param name="saveName">저장 슬롯 이름</param>
        public static void BackupPrefs(Action<bool> onComplete = null, string saveName = DefaultSaveName)
        {
            string json = SWPlayerPrefs.ExportSlotToJson(saveName, IsCloudBackupKey);
            Save(json, onComplete, saveName);
        }

        /// <summary>
        /// SWPlayerPrefs의 모든 데이터를 클라우드에 백업합니다. (비동기)
        /// </summary>
        /// <param name="saveName">저장 슬롯 이름</param>
        /// <returns>성공 여부</returns>
        public static Task<bool> BackupPrefsAsync(string saveName = DefaultSaveName)
        {
            return SaveAsync(SWPlayerPrefs.ExportSlotToJson(saveName, IsCloudBackupKey), saveName);
        }

        private static bool IsCloudBackupKey(string key)
        {
            return !key.StartsWith(LocalFallbackKey, StringComparison.Ordinal);
        }

        /// <summary>
        /// 클라우드에서 데이터를 받아 SWPlayerPrefs로 복원합니다. (콜백)
        /// </summary>
        /// <param name="onComplete">완료 콜백 (성공 여부)</param>
        /// <param name="merge">true면 병합, false면 전체 덮어쓰기</param>
        /// <param name="saveName">저장 슬롯 이름</param>
        public static void RestorePrefs(Action<bool> onComplete = null, bool merge = false, string saveName = DefaultSaveName)
        {
            Load((success, json) =>
            {
                if (!success || string.IsNullOrEmpty(json))
                {
                    onComplete?.Invoke(false);
                    return;
                }

                bool result = merge
                    ? SWPlayerPrefs.MergeFromJson(json, saveName)
                    : SWPlayerPrefs.ImportFromJson(json, saveName);
                onComplete?.Invoke(result);
            }, saveName);
        }

        /// <summary>
        /// 클라우드에서 데이터를 받아 SWPlayerPrefs로 복원합니다. (비동기)
        /// </summary>
        /// <param name="merge">true면 병합, false면 전체 덮어쓰기</param>
        /// <param name="saveName">저장 슬롯 이름</param>
        /// <returns>성공 여부</returns>
        public static async Task<bool> RestorePrefsAsync(bool merge = false, string saveName = DefaultSaveName)
        {
            var (success, json) = await LoadAsync(saveName);
            if (!success || string.IsNullOrEmpty(json)) return false;

            return merge
                ? SWPlayerPrefs.MergeFromJson(json, saveName)
                : SWPlayerPrefs.ImportFromJson(json, saveName);
        }
        #endregion // SWPlayerPrefs 통합
    }
}
