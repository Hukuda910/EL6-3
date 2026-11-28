using System;
using System.Collections.Generic;
using System.Diagnostics;
using Team3.Battle;
using Team3.Market;
using Unity.Netcode;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Random = System.Random;

namespace Team3.Game.Network
{
    /// <summary>文字列の配列（RPC で string[] を直接送れないため）。</summary>
    public struct NetStringArray : INetworkSerializable
    {
        public string[] Items;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            int count = Items?.Length ?? 0;
            serializer.SerializeValue(ref count);
            if (serializer.IsReader) Items = new string[count];
            for (int i = 0; i < count; i++)
            {
                string s = serializer.IsReader ? null : Items[i] ?? "";
                serializer.SerializeValue(ref s);
                Items[i] = s;
            }
        }
    }

    /// <summary>戦闘結果の 1 行。</summary>
    public struct BattleResultEntry : INetworkSerializable
    {
        public int Rank;
        public int PlayerId;
        public string Name;
        public int Kills;
        public int Deaths;
        public int Damage;
        public bool Survived;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            if (serializer.IsWriter) Name ??= "";
            serializer.SerializeValue(ref Rank);
            serializer.SerializeValue(ref PlayerId);
            serializer.SerializeValue(ref Name);
            serializer.SerializeValue(ref Kills);
            serializer.SerializeValue(ref Deaths);
            serializer.SerializeValue(ref Damage);
            serializer.SerializeValue(ref Survived);
        }
    }

    /// <summary>
    /// 戦闘フェーズの同期。MarketSession と同じ NetworkObject に付ける。
    ///
    /// 戦闘中はプレイヤーの操作が無いので、サーバーは開始時に BattleSetup（全員の能力値と乱数シード）を配るだけ。
    /// 各端末は同じ BattleSimulation をサーバー時刻に合わせて進め、毎ティックの通信なしに同じ戦闘を表示する。
    /// 順位はサーバーの計算結果を正とし、終了時に配る。途中参加・再接続した端末は最初から早送りして追いつく。
    /// </summary>
    [RequireComponent(typeof(MarketSession))]
    public class BattleSession : NetworkBehaviour
    {
        private const int ResultsChunkSize = 25;
        private const int ChecksumIntervalTicks = 150;
        private const double FrameBudgetMs = 8;

        public static BattleSession Instance { get; private set; }

        private MarketSession _market;
        private BattleSetup _setup;
        private double _startTime;
        private readonly Dictionary<int, ulong> _expectedChecksums = new Dictionary<int, ulong>();
        private bool _desyncReported;
        private BattleResultEntry[] _resultsBuffer;

        /// <summary>現在の戦闘（無ければ null）。描画はこれを読む。</summary>
        public BattleSimulation Simulation { get; private set; }

        /// <summary>サーバー時刻から見た、本来いるべきティック（小数部は描画の補間に使う）。</summary>
        public double TargetTickExact { get; private set; }

        /// <summary>このクライアントの戦車番号（いなければ -1）。</summary>
        public int LocalTankIndex { get; private set; } = -1;

        public BattleResultEntry[] Results { get; private set; }

        public event Action SimulationStarted;
        public event Action ResultsReceived;

        private void Awake()
        {
            Instance = this;
            _market = GetComponent<MarketSession>();
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            Clear();
            _market.Phase.OnValueChanged += OnPhaseChanged;
            if (IsServer) _market.ServerPlayerRegistered += OnServerPlayerRegistered;
        }

        public override void OnNetworkDespawn()
        {
            _market.Phase.OnValueChanged -= OnPhaseChanged;
            if (IsServer) _market.ServerPlayerRegistered -= OnServerPlayerRegistered;
            Clear();
        }

        private void OnPhaseChanged(GamePhase previous, GamePhase current)
        {
            // 取引に戻ったら戦闘を片付ける
            if (current == GamePhase.Lobby || current == GamePhase.Trading) Clear();
        }

        private void Clear()
        {
            _setup = null;
            Simulation = null;
            Results = null;
            LocalTankIndex = -1;
            _expectedChecksums.Clear();
            _desyncReported = false;
        }

        // ================================================================ server

        /// <summary>
        /// 戦闘を始める（サーバーのみ。取引終了後に呼ぶ）。rule を省略するとランダム。
        /// 能力値は各プレイヤーの保有数から決まる。
        /// </summary>
        public void StartBattle(BattleRule? rule = null)
        {
            if (!IsServer || _market.Phase.Value != GamePhase.Finished) return;
            var exchange = _market.ServerExchange;
            var config = _market.Config;
            if (exchange == null || config == null) return;

            var players = new List<(int, string, int[])>();
            foreach (var p in exchange.Players)
            {
                var holdings = new int[exchange.AssetCount];
                for (int i = 0; i < holdings.Length; i++) holdings[i] = p.GetHolding(i);
                players.Add((_market.GetPlayerId(p.PlayerKey), p.DisplayName, holdings));
            }
            if (players.Count == 0)
            {
                Debug.LogWarning("[BattleSession] 参加者がいないので戦闘を始められません");
                return;
            }

            var random = new Random();
            var chosen = rule ?? (random.Next(2) == 0 ? BattleRule.BattleRoyale : BattleRule.Deathmatch);
            ulong seed = ((ulong)(uint)random.Next() << 32) | (uint)random.Next();
            var setup = BattleSetup.Create(config.Battle, chosen, seed, players);
            double startTime = NetworkManager.ServerTime.Time + Math.Max(0, config.BattleCountdownSeconds);

            Begin(setup, startTime);
            BattleSetupRpc(setup.ToRaw(), new NetStringArray { Items = setup.Names() }, startTime);
            _market.SetPhase(GamePhase.Battle);
            Debug.Log($"[BattleSession] 戦闘開始: {chosen}, {players.Count} 人, seed {seed}");
        }

        private void OnServerPlayerRegistered(ulong clientId)
        {
            if (_setup == null) return;
            var phase = _market.Phase.Value;
            if (phase != GamePhase.Battle && phase != GamePhase.BattleResult) return;

            BattleSetupTargetedRpc(_setup.ToRaw(), new NetStringArray { Items = _setup.Names() }, _startTime,
                RpcTarget.Single(clientId, RpcTargetUse.Temp));
            if (phase == GamePhase.BattleResult && Results != null)
                foreach (var (chunk, offset) in Chunks(Results))
                    ResultsTargetedRpc(chunk, offset, Results.Length, RpcTarget.Single(clientId, RpcTargetUse.Temp));
        }

        private void FinishOnServer()
        {
            var ranking = Simulation.GetRanking();
            var entries = new BattleResultEntry[ranking.Count];
            for (int i = 0; i < ranking.Count; i++)
            {
                var r = ranking[i];
                entries[i] = new BattleResultEntry
                {
                    Rank = r.Rank, PlayerId = r.PlayerId, Name = r.Name, Kills = r.Kills, Deaths = r.Deaths,
                    Damage = r.DamageDealt, Survived = r.Survived,
                };
            }
            SetResults(entries);
            foreach (var (chunk, offset) in Chunks(entries))
                ResultsRpc(chunk, offset, entries.Length);
            _market.SetPhase(GamePhase.BattleResult);
            Debug.Log($"[BattleSession] 戦闘終了: tick {Simulation.Tick}, 1 位 {(entries.Length > 0 ? entries[0].Name : "-")}");
        }

        // ================================================================ 共通: シミュレーションを進める

        private void Begin(BattleSetup setup, double startTime)
        {
            Clear();
            _setup = setup;
            _startTime = startTime;
            Simulation = new BattleSimulation(setup);
            for (int i = 0; i < setup.Players.Count; i++)
                if (setup.Players[i].PlayerId == _market.LocalPlayerId && !IsServer) LocalTankIndex = i;
            SimulationStarted?.Invoke();
        }

        private void Update()
        {
            if (Simulation == null || !IsSpawned) return;

            double now = NetworkManager.ServerTime.Time;
            TargetTickExact = Math.Max(0, (now - _startTime) * _setup.TickRate);
            int target = (int)Math.Floor(TargetTickExact);

            // 遅れていたら追いつく（1 フレームで使う時間には上限を設ける）
            var sw = Stopwatch.StartNew();
            while (!Simulation.IsFinished && Simulation.Tick < target)
            {
                Simulation.Step();
                if (IsServer && Simulation.Tick % ChecksumIntervalTicks == 0)
                    ChecksumRpc(Simulation.Tick, Simulation.Checksum());
                else if (!IsServer) VerifyChecksum();
                if (sw.Elapsed.TotalMilliseconds > FrameBudgetMs) break;
            }

            if (IsServer && Simulation.IsFinished && _market.Phase.Value == GamePhase.Battle)
                FinishOnServer();
        }

        /// <summary>カウントダウンの残り秒数（開始後は 0）。</summary>
        public double CountdownRemaining =>
            Simulation == null || !IsSpawned ? 0 : Math.Max(0, _startTime - NetworkManager.ServerTime.Time);

        /// <summary>シミュレーションが表示時刻に追いついているか（早送り中は false）。</summary>
        public bool IsCaughtUp => Simulation != null && (Simulation.IsFinished || Simulation.Tick >= (int)Math.Floor(TargetTickExact) - 1);

        private void VerifyChecksum()
        {
            if (!_expectedChecksums.TryGetValue(Simulation.Tick, out var expected)) return;
            _expectedChecksums.Remove(Simulation.Tick);
            if (expected == Simulation.Checksum() || _desyncReported) return;
            _desyncReported = true;
            Debug.LogError($"[BattleSession] サーバーと戦闘の状態がずれています（tick {Simulation.Tick}）。順位はサーバーの結果が使われます。");
        }

        // ================================================================ RPC

        [Rpc(SendTo.ClientsAndHost)]
        private void BattleSetupRpc(long[] raw, NetStringArray names, double startTime)
        {
            if (IsServer) return;
            Begin(BattleSetup.FromRaw(raw, names.Items), startTime);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void BattleSetupTargetedRpc(long[] raw, NetStringArray names, double startTime, RpcParams rpcParams)
        {
            Begin(BattleSetup.FromRaw(raw, names.Items), startTime);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ChecksumRpc(int tick, ulong checksum)
        {
            if (IsServer || Simulation == null) return;
            if (Simulation.Tick >= tick) return; // すでに通り過ぎた（途中参加など）
            _expectedChecksums[tick] = checksum;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ResultsRpc(BattleResultEntry[] chunk, int offset, int total)
        {
            if (IsServer) return;
            ReceiveChunk(chunk, offset, total);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void ResultsTargetedRpc(BattleResultEntry[] chunk, int offset, int total, RpcParams rpcParams)
        {
            ReceiveChunk(chunk, offset, total);
        }

        private void ReceiveChunk(BattleResultEntry[] chunk, int offset, int total)
        {
            if (offset == 0 || _resultsBuffer == null || _resultsBuffer.Length != total)
                _resultsBuffer = new BattleResultEntry[Math.Max(0, total)];
            if (chunk != null && offset >= 0)
                Array.Copy(chunk, 0, _resultsBuffer, offset, Math.Min(chunk.Length, total - offset));
            if (offset + (chunk?.Length ?? 0) >= total) SetResults(_resultsBuffer);
        }

        private void SetResults(BattleResultEntry[] entries)
        {
            Results = entries;
            ResultsReceived?.Invoke();
        }

        private static IEnumerable<(BattleResultEntry[] chunk, int offset)> Chunks(BattleResultEntry[] entries)
        {
            if (entries.Length == 0)
            {
                yield return (Array.Empty<BattleResultEntry>(), 0);
                yield break;
            }
            for (int offset = 0; offset < entries.Length; offset += ResultsChunkSize)
            {
                var chunk = new BattleResultEntry[Math.Min(ResultsChunkSize, entries.Length - offset)];
                Array.Copy(entries, offset, chunk, 0, chunk.Length);
                yield return (chunk, offset);
            }
        }
    }
}
