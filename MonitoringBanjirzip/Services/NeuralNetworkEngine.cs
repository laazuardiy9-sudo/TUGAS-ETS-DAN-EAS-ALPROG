using System;
using System.Collections.Generic;

namespace MonitoringBanjir.Services
{
    /// <summary>
    /// Implementasi Native C# untuk Artificial Neural Network (Feed Forward & Backpropagation).
    /// Arsitektur: Input Layer (2 Node) -> Hidden Layer (4 Node) -> Output Layer (1 Node).
    /// Input: [Tinggi Air (Normalisasi 0-1), Curah Hujan (Normalisasi 0-1)]
    /// Output: Probabilitas Banjir (0.0 sampai 1.0)
    /// </summary>
    public class NeuralNetworkEngine
    {
        private int InputCount;
        private int HiddenCount;
        private int OutputCount;

        // Weights & Biases
        private double[,] weightsInputHidden;
        private double[] weightsHiddenOutput;
        private double[] biasHidden;
        private double biasOutput;

        // Learning Rate
        private double learningRate = 0.1;
        private Random rand = new Random();

        public NeuralNetworkEngine(int inputNodes = 2, int hiddenNodes = 4, int outputNodes = 1)
        {
            InputCount = inputNodes;
            HiddenCount = hiddenNodes;
            OutputCount = outputNodes;

            weightsInputHidden = new double[InputCount, HiddenCount];
            weightsHiddenOutput = new double[HiddenCount];
            biasHidden = new double[HiddenCount];
            
            // Inisialisasi bobot acak antara -0.5 sampai 0.5
            for (int i = 0; i < InputCount; i++)
                for (int j = 0; j < HiddenCount; j++)
                    weightsInputHidden[i, j] = (rand.NextDouble() - 0.5);

            for (int j = 0; j < HiddenCount; j++)
            {
                weightsHiddenOutput[j] = (rand.NextDouble() - 0.5);
                biasHidden[j] = (rand.NextDouble() - 0.5);
            }
            biasOutput = (rand.NextDouble() - 0.5);
        }

        // Fungsi Aktivasi Sigmoid
        private double Sigmoid(double x) => 1.0 / (1.0 + Math.Exp(-x));
        
        // Turunan Sigmoid untuk Backpropagation
        private double SigmoidDerivative(double x) => x * (1.0 - x);

        /// <summary>
        /// Algoritma Feed Forward: Menerima input dan menghasilkan prediksi probabilitas.
        /// </summary>
        public double Predict(double[] inputs)
        {
            if (inputs.Length != InputCount) throw new ArgumentException("Jumlah input tidak sesuai.");

            // Hitung Hidden Layer
            double[] hiddenOutputs = new double[HiddenCount];
            for (int j = 0; j < HiddenCount; j++)
            {
                double sum = biasHidden[j];
                for (int i = 0; i < InputCount; i++)
                {
                    sum += inputs[i] * weightsInputHidden[i, j];
                }
                hiddenOutputs[j] = Sigmoid(sum);
            }

            // Hitung Output Layer
            double finalOutput = biasOutput;
            for (int j = 0; j < HiddenCount; j++)
            {
                finalOutput += hiddenOutputs[j] * weightsHiddenOutput[j];
            }
            return Sigmoid(finalOutput);
        }

        /// <summary>
        /// Algoritma Backpropagation: Melatih model dengan data historis.
        /// Menggunakan Error (Target - Prediksi) untuk menyesuaikan Weight & Bias.
        /// </summary>
        public void Train(double[] inputs, double target)
        {
            // === 1. FEED FORWARD (Mendapatkan prediksi saat ini) ===
            double[] hiddenOutputs = new double[HiddenCount];
            for (int j = 0; j < HiddenCount; j++)
            {
                double sum = biasHidden[j];
                for (int i = 0; i < InputCount; i++)
                    sum += inputs[i] * weightsInputHidden[i, j];
                hiddenOutputs[j] = Sigmoid(sum);
            }

            double finalOutput = biasOutput;
            for (int j = 0; j < HiddenCount; j++)
                finalOutput += hiddenOutputs[j] * weightsHiddenOutput[j];
            finalOutput = Sigmoid(finalOutput);

            // === 2. BACKPROPAGATION (Menghitung Error) ===
            double errorOutput = target - finalOutput;
            double deltaOutput = errorOutput * SigmoidDerivative(finalOutput);

            double[] errorHidden = new double[HiddenCount];
            double[] deltaHidden = new double[HiddenCount];

            for (int j = 0; j < HiddenCount; j++)
            {
                errorHidden[j] = deltaOutput * weightsHiddenOutput[j];
                deltaHidden[j] = errorHidden[j] * SigmoidDerivative(hiddenOutputs[j]);
            }

            // === 3. UPDATE WEIGHTS & BIASES ===
            // Update Bobot Hidden -> Output
            for (int j = 0; j < HiddenCount; j++)
            {
                weightsHiddenOutput[j] += learningRate * deltaOutput * hiddenOutputs[j];
            }
            biasOutput += learningRate * deltaOutput;

            // Update Bobot Input -> Hidden
            for (int i = 0; i < InputCount; i++)
            {
                for (int j = 0; j < HiddenCount; j++)
                {
                    weightsInputHidden[i, j] += learningRate * deltaHidden[j] * inputs[i];
                }
            }
            for (int j = 0; j < HiddenCount; j++)
            {
                biasHidden[j] += learningRate * deltaHidden[j];
            }
        }

        /// <summary>
        /// Melatih neural network dengan banyak epoch menggunakan data dummy historis.
        /// Menunjukkan proses training di background.
        /// </summary>
        public void PretrainModel(int epochs = 2000)
        {
            // Format: { {WaterLevel_Norm, Rainfall_Norm}, Target_Probability }
            // Normalisasi Asumsi: Max Water=300cm, Max Rain=50mm
            var trainingData = new List<Tuple<double[], double>>
            {
                new Tuple<double[], double>(new double[]{ 50.0/300, 2.0/50 }, 0.0),   // Aman
                new Tuple<double[], double>(new double[]{ 80.0/300, 5.0/50 }, 0.1),   // Aman
                new Tuple<double[], double>(new double[]{ 120.0/300, 15.0/50 }, 0.4), // Waspada
                new Tuple<double[], double>(new double[]{ 190.0/300, 25.0/50 }, 0.7), // Siaga
                new Tuple<double[], double>(new double[]{ 260.0/300, 45.0/50 }, 0.95) // Bahaya
            };

            for (int epoch = 0; epoch < epochs; epoch++)
            {
                foreach (var data in trainingData)
                {
                    Train(data.Item1, data.Item2);
                }
            }
        }

        /// <summary>
        /// Utility untuk memprediksi berdasarkan data riil tanpa perlu normalize manual di UI
        /// </summary>
        public string PredictRiskStatus(double waterLevel, double rainfall)
        {
            double wNorm = Math.Min(waterLevel / 300.0, 1.0);
            double rNorm = Math.Min(rainfall / 50.0, 1.0);

            double prob = Predict(new double[] { wNorm, rNorm });
            string status = prob switch
            {
                > 0.8 => "BAHAYA (Prob. Banjir Tinggi)",
                > 0.5 => "SIAGA (Prob. Banjir Sedang)",
                > 0.2 => "WASPADA (Prob. Banjir Rendah)",
                _ => "AMAN (Tidak Berpotensi Banjir)"
            };

            return $"Prediksi NN: {prob * 100:F1}% -> {status}";
        }
    }
}
