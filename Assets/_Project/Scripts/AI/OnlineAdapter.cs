using System;
using System.IO;

namespace NemesisProtocol.AI
{
    /// <summary>
    /// Pure C# online adaptation class for Boss DNA evolution.
    /// </summary>
    public class OnlineAdapter
    {
        // 6x12 weight matrix for mapping habits to action probabilities
        private float[,] _weights;
        
        // 6 feint delays (one per action) in range [0f..0.25f]
        private float[] _feintDelays;
        
        // 256-entry replay buffer for experience sampling
        private ExperienceBufferEntry[] _replayBuffer;
        private int _bufferIndex;
        private int _bufferSize;
        
        // Current generation counter
        public int Generation { get; private set; }
        
        /// <summary>
        /// Represents an experience entry in the replay buffer.
        /// </summary>
        private struct ExperienceBufferEntry
        {
            public HabitVector habits;
            public BossAction action;
            public bool landedHit;
        }

        /// <summary>
        /// Initializes a new instance of the OnlineAdapter class with random weights and feint delays.
        /// </summary>
        public OnlineAdapter()
        {
            _weights = new float[6, 12];
            _feintDelays = new float[6];
            _replayBuffer = new ExperienceBufferEntry[256];
            _bufferIndex = 0;
            _bufferSize = 0;
            Generation = 0;
            
            // Initialize weights with small random values
            var random = new Random();
            for (int i = 0; i < 6; i++)
            {
                for (int j = 0; j < 12; j++)
                {
                    _weights[i, j] = (float)(random.NextDouble() * 0.1f - 0.05f);
                }
            }
            
            // Initialize feint delays with small random values
            for (int i = 0; i < 6; i++)
            {
                _feintDelays[i] = (float)(random.NextDouble() * 0.25f);
            }
        }

        /// <summary>
        /// Records an experience entry in the replay buffer.
        /// </summary>
        /// <param name="habits">The habit vector observed</param>
        /// <param name="action">The action taken</param>
        /// <param name="landedHit">Whether the action landed a hit</param>
        public void RecordExperience(HabitVector habits, BossAction action, bool landedHit)
        {
            _replayBuffer[_bufferIndex] = new ExperienceBufferEntry
            {
                habits = habits,
                action = action,
                landedHit = landedHit
            };
            
            _bufferIndex = (_bufferIndex + 1) % _replayBuffer.Length;
            
            if (_bufferSize < _replayBuffer.Length)
            {
                _bufferSize++;
            }
        }

        /// <summary>
        /// Evolves the weights and feint delays based on experience using gradient descent.
        /// </summary>
        /// <param name="gradientSteps">Number of gradient steps to perform</param>
        /// <param name="learningRate">Learning rate for gradient descent</param>
        public void EvolveBetweenRounds(int gradientSteps = 50, float learningRate = 0.02f)
        {
            if (_bufferSize == 0) return;
            
            // Perform gradient steps
            for (int step = 0; step < gradientSteps; step++)
            {
                // Sample a random experience from the buffer
                int sampleIndex = new Random().Next(_bufferSize);
                var entry = _replayBuffer[sampleIndex];
                
                // Convert habits to array for processing
                float[] habitArray = HabitVectorToArray(entry.habits);
                
                // Compute action probabilities using current weights and habits
                float[] actionProbs = new float[6];
                for (int i = 0; i < 6; i++)
                {
                    float sum = 0f;
                    for (int j = 0; j < 12; j++)
                    {
                        sum += _weights[i, j] * habitArray[j];
                    }
                    actionProbs[i] = sum;
                }
                
                // Apply softmax to get probabilities
                float[] softmaxProbs = Softmax(actionProbs);
                
                // Compute gradient for weights and feint delays
                float targetProb = entry.landedHit ? 1f : 0f;
                int actionIndex = (int)entry.action;
                
                // Update weights using gradient descent
                for (int i = 0; i < 6; i++)
                {
                    for (int j = 0; j < 12; j++)
                    {
                        float gradient = (softmaxProbs[i] - targetProb) * habitArray[j];
                        _weights[i, j] -= learningRate * gradient;
                    }
                }
                
                // Update feint delays
                float feintGradient = softmaxProbs[actionIndex] - targetProb;
                _feintDelays[actionIndex] -= learningRate * feintGradient;
                
                // Clamp feint delays to [0f, 0.25f]
                _feintDelays[actionIndex] = Math.Max(0f, Math.Min(0.25f, _feintDelays[actionIndex]));
            }
            
            // Increment generation
            Generation++;
        }

        /// <summary>
        /// Applies the adaptation to generate a new action based on current habits.
        /// </summary>
        /// <param name="baseAction">The base action to adapt</param>
        /// <param name="habits">Current habit vector</param>
        /// <param name="feintDelay">Output feint delay for the action</param>
        /// <param name="normalizedScores">Output normalized scores for all actions</param>
        /// <returns>Adapted BossAction</returns>
        public BossAction ApplyAdaptation(BossAction baseAction, HabitVector habits, out float feintDelay, out float[] normalizedScores)
        {
            // Convert habits to array for processing
            float[] habitArray = HabitVectorToArray(habits);
            
            // Compute action scores using weights and habits
            float[] actionScores = new float[6];
            for (int i = 0; i < 6; i++)
            {
                float sum = 0f;
                for (int j = 0; j < 12; j++)
                {
                    sum += _weights[i, j] * habitArray[j];
                }
                actionScores[i] = sum;
            }
            
            // Apply softmax to get probabilities
            normalizedScores = Softmax(actionScores);
            
            // Select action based on probabilities
            float randomValue = new Random().NextSingle();
            float cumulative = 0f;
            BossAction selectedAction = baseAction; // Default to base action
            
            for (int i = 0; i < 6; i++)
            {
                cumulative += normalizedScores[i];
                if (randomValue <= cumulative)
                {
                    selectedAction = (BossAction)i;
                    break;
                }
            }
            
            // Set the feint delay for the selected action
            int selectedIndex = (int)selectedAction;
            feintDelay = _feintDelays[selectedIndex];
            
            return selectedAction;
        }

        /// <summary>
        /// Serializes the DNA of this adapter to a byte array.
        /// Format: "NEMS" header (4 bytes), version (1 byte), weights (6x12 floats), feint delays (6 floats).
        /// </summary>
        /// <returns>Serialized byte array</returns>
        public byte[] SerializeDNA()
        {
            using (var ms = new MemoryStream())
            {
                // Write header "NEMS"
                ms.Write(new byte[] { (byte)'N', (byte)'E', (byte)'M', (byte)'S' }, 0, 4);
                
                // Write version (1)
                ms.WriteByte(1);
                
                // Write weights
                for (int i = 0; i < 6; i++)
                {
                    for (int j = 0; j < 12; j++)
                    {
                        byte[] floatBytes = BitConverter.GetBytes(_weights[i, j]);
                        ms.Write(floatBytes, 0, 4);
                    }
                }
                
                // Write feint delays
                for (int i = 0; i < 6; i++)
                {
                    byte[] floatBytes = BitConverter.GetBytes(_feintDelays[i]);
                    ms.Write(floatBytes, 0, 4);
                }
                
                return ms.ToArray();
            }
        }

        /// <summary>
        /// Deserializes DNA from a byte array.
        /// </summary>
        /// <param name="data">Byte array containing serialized DNA</param>
        public void DeserializeDNA(byte[] data)
        {
            if (data == null || data.Length < 5) return;
            
            // Check header
            if (data[0] != (byte)'N' || data[1] != (byte)'E' || data[2] != (byte)'M' || data[3] != (byte)'S')
                return;
            
            // Check version (only support version 1)
            if (data[4] != 1) return;
            
            int offset = 5; // Skip header + version
            
            // Read weights
            for (int i = 0; i < 6; i++)
            {
                for (int j = 0; j < 12; j++)
                {
                    _weights[i, j] = BitConverter.ToSingle(data, offset);
                    offset += 4;
                }
            }
            
            // Read feint delays
            for (int i = 0; i < 6; i++)
            {
                _feintDelays[i] = BitConverter.ToSingle(data, offset);
                offset += 4;
            }
        }

        /// <summary>
        /// Converts HabitVector to float array for processing.
        /// </summary>
        /// <param name="habits">Input habit vector</param>
        /// <returns>Float array representation of habits</returns>
        private float[] HabitVectorToArray(HabitVector habits)
        {
            float[] habitArray = new float[12];
            habitArray[0] = habits.DodgeLeftRatio;
            habitArray[1] = habits.DodgeRightRatio;
            habitArray[2] = habits.DodgeBackRatio;
            habitArray[3] = habits.RangedUptimeRatio;
            habitArray[4] = habits.MeleeGreedRatio;
            habitArray[5] = habits.AvgEngagementDistanceNormalized;
            habitArray[6] = habits.HealHpThreshold;
            habitArray[7] = habits.AttackAfterDodgeRate;
            habitArray[8] = habits.BlockOrParryRate;
            habitArray[9] = habits.MutationArmorLevel;
            habitArray[10] = habits.MutationTailLevel;
            habitArray[11] = habits.MutationAuraLevel;
            return habitArray;
        }

        /// <summary>
        /// Applies softmax activation to an array of scores.
        /// </summary>
        /// <param name="scores">Array of unnormalized scores</param>
        /// <returns>Normalized probabilities</returns>
        private float[] Softmax(float[] scores)
        {
            // Find maximum score for numerical stability
            float maxScore = float.MinValue;
            for (int i = 0; i < scores.Length; i++)
            {
                if (scores[i] > maxScore)
                    maxScore = scores[i];
            }
            
            // Compute exponentials and sum
            float sum = 0f;
            float[] probabilities = new float[scores.Length];
            for (int i = 0; i < scores.Length; i++)
            {
                probabilities[i] = (float)Math.Exp(scores[i] - maxScore);
                sum += probabilities[i];
            }
            
            // Normalize
            for (int i = 0; i < probabilities.Length; i++)
            {
                probabilities[i] /= sum;
            }
            
            return probabilities;
        }
    }
}