using System;
using System.IO;
using NemesisProtocol.Core;

namespace NemesisProtocol.AI
{
    /// <summary>
    /// Pure C# online adaptation class for Boss DNA evolution.
    /// Zero MonoBehaviour or UnityEngine dependencies.
    /// </summary>
    public class OnlineAdapter
    {
        public const int ActionCount = 6;
        public const int HabitCount = HabitVector.FloatCount; // 12
        public const int ReplayCapacity = 256;
        public const byte FormatVersion = 1;
        public const float MaxFeintDelay = 0.25f;
        private const float BaseActionLogitBias = 1.1f;
        private const float WeightClamp = 5f;
        private const int HeaderSize = 5; // "NEMS" (4) + version (1)
        private const int ExpectedV1ByteLength = HeaderSize + (ActionCount * HabitCount + ActionCount) * 4;

        private readonly float[,] _weights;
        private readonly float[] _feintDelays;
        private readonly ExperienceBufferEntry[] _replayBuffer;
        private readonly float[] _habitScratch = new float[HabitCount];
        private readonly float[] _logitScratch = new float[ActionCount];
        private readonly Random _rng;

        private int _bufferIndex;
        private int _bufferSize;

        public int Generation { get; private set; }

        private struct ExperienceBufferEntry
        {
            public HabitVector Habits;
            public BossAction Action;
            public bool LandedHit;
        }

        public OnlineAdapter(int? seed = null)
        {
            _weights = new float[ActionCount, HabitCount];
            _feintDelays = new float[ActionCount];
            _replayBuffer = new ExperienceBufferEntry[ReplayCapacity];
            _rng = seed.HasValue ? new Random(seed.Value) : new Random();
            _bufferIndex = 0;
            _bufferSize = 0;
            Generation = 0;

            for (int i = 0; i < ActionCount; i++)
            {
                for (int j = 0; j < HabitCount; j++)
                {
                    _weights[i, j] = (float)(_rng.NextDouble() * 0.1 - 0.05);
                }
                _feintDelays[i] = (float)(_rng.NextDouble() * 0.08);
            }
        }

        public void RecordExperience(HabitVector habits, BossAction action, bool landedHit)
        {
            _replayBuffer[_bufferIndex] = new ExperienceBufferEntry
            {
                Habits = habits,
                Action = action,
                LandedHit = landedHit
            };

            _bufferIndex = (_bufferIndex + 1) % _replayBuffer.Length;
            if (_bufferSize < _replayBuffer.Length)
            {
                _bufferSize++;
            }
        }

        public void EvolveBetweenRounds(int gradientSteps = 50, float learningRate = 0.02f)
        {
            if (_bufferSize == 0)
                return;

            for (int step = 0; step < gradientSteps; step++)
            {
                int sampleIndex = _rng.Next(_bufferSize);
                ExperienceBufferEntry entry = _replayBuffer[sampleIndex];

                entry.Habits.CopyToArray(_habitScratch, 0);

                for (int i = 0; i < ActionCount; i++)
                {
                    float sum = 0f;
                    for (int j = 0; j < HabitCount; j++)
                    {
                        sum += _weights[i, j] * _habitScratch[j];
                    }
                    _logitScratch[i] = sum;
                }

                float[] softmaxProbs = Softmax(_logitScratch);
                int actionIndex = (int)entry.Action;
                if (actionIndex < 0 || actionIndex >= ActionCount)
                    continue;

                // Contextual-bandit policy gradient (log-softmax weighted by hit/whiff outcome)
                float advantage = entry.LandedHit ? 1f : -0.5f;
                for (int i = 0; i < ActionCount; i++)
                {
                    float indicator = (i == actionIndex) ? 1f : 0f;
                    float error = (softmaxProbs[i] - indicator) * advantage;

                    for (int j = 0; j < HabitCount; j++)
                    {
                        float updated = _weights[i, j] - learningRate * error * _habitScratch[j];
                        _weights[i, j] = Math.Max(-WeightClamp, Math.Min(WeightClamp, updated));
                    }
                }

                // Slightly nudge feint delay up on whiff (baiting early dodges) and stabilize on hit
                float feintDelta = entry.LandedHit ? -0.25f * learningRate : 0.5f * learningRate;
                _feintDelays[actionIndex] = Math.Max(0f, Math.Min(MaxFeintDelay, _feintDelays[actionIndex] + feintDelta));
            }

            Generation++;
        }

        public BossAction ApplyAdaptation(BossAction baseAction, HabitVector habits, out float feintDelay, out float[] normalizedScores)
        {
            habits.CopyToArray(_habitScratch, 0);

            int baseIndex = (int)baseAction;
            for (int i = 0; i < ActionCount; i++)
            {
                float sum = (i == baseIndex) ? BaseActionLogitBias : 0f;
                for (int j = 0; j < HabitCount; j++)
                {
                    sum += _weights[i, j] * _habitScratch[j];
                }
                _logitScratch[i] = sum;
            }

            normalizedScores = Softmax(_logitScratch);

            float randomValue = (float)_rng.NextDouble();
            float cumulative = 0f;
            BossAction selectedAction = baseAction;

            for (int i = 0; i < ActionCount; i++)
            {
                cumulative += normalizedScores[i];
                if (randomValue <= cumulative)
                {
                    selectedAction = (BossAction)i;
                    break;
                }
            }

            feintDelay = _feintDelays[(int)selectedAction];
            return selectedAction;
        }

        public byte[] SerializeDNA()
        {
            using (var ms = new MemoryStream(ExpectedV1ByteLength + 4))
            {
                // 4-byte "NEMS" header + 1-byte version
                ms.WriteByte((byte)'N');
                ms.WriteByte((byte)'E');
                ms.WriteByte((byte)'M');
                ms.WriteByte((byte)'S');
                ms.WriteByte(FormatVersion);

                for (int i = 0; i < ActionCount; i++)
                {
                    for (int j = 0; j < HabitCount; j++)
                    {
                        byte[] floatBytes = BitConverter.GetBytes(_weights[i, j]);
                        ms.Write(floatBytes, 0, 4);
                    }
                }

                for (int i = 0; i < ActionCount; i++)
                {
                    byte[] floatBytes = BitConverter.GetBytes(_feintDelays[i]);
                    ms.Write(floatBytes, 0, 4);
                }

                // Append generation counter for persistence across sessions
                byte[] genBytes = BitConverter.GetBytes(Generation);
                ms.Write(genBytes, 0, 4);

                return ms.ToArray();
            }
        }

        public void DeserializeDNA(byte[] data)
        {
            if (data == null || data.Length < ExpectedV1ByteLength)
                return;

            if (data[0] != (byte)'N' || data[1] != (byte)'E' || data[2] != (byte)'M' || data[3] != (byte)'S')
                return;

            if (data[4] != FormatVersion)
                return;

            int offset = HeaderSize;

            for (int i = 0; i < ActionCount; i++)
            {
                for (int j = 0; j < HabitCount; j++)
                {
                    float w = BitConverter.ToSingle(data, offset);
                    offset += 4;
                    if (!float.IsNaN(w) && !float.IsInfinity(w))
                    {
                        _weights[i, j] = Math.Max(-WeightClamp, Math.Min(WeightClamp, w));
                    }
                }
            }

            for (int i = 0; i < ActionCount; i++)
            {
                float d = BitConverter.ToSingle(data, offset);
                offset += 4;
                if (!float.IsNaN(d) && !float.IsInfinity(d))
                {
                    _feintDelays[i] = Math.Max(0f, Math.Min(MaxFeintDelay, d));
                }
            }

            if (offset + 4 <= data.Length)
            {
                int gen = BitConverter.ToInt32(data, offset);
                Generation = Math.Max(0, gen);
            }
        }

        private static float[] Softmax(float[] scores)
        {
            float maxScore = float.MinValue;
            for (int i = 0; i < scores.Length; i++)
            {
                if (scores[i] > maxScore)
                    maxScore = scores[i];
            }

            float sum = 0f;
            float[] probabilities = new float[scores.Length];
            for (int i = 0; i < scores.Length; i++)
            {
                probabilities[i] = (float)Math.Exp(scores[i] - maxScore);
                sum += probabilities[i];
            }

            if (sum <= 0f || float.IsNaN(sum) || float.IsInfinity(sum))
            {
                float uniform = 1f / scores.Length;
                for (int i = 0; i < probabilities.Length; i++)
                {
                    probabilities[i] = uniform;
                }
                return probabilities;
            }

            for (int i = 0; i < probabilities.Length; i++)
            {
                probabilities[i] /= sum;
            }

            return probabilities;
        }
    }
}
