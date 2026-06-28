using System;
using System.Collections.Generic;
using System.Linq;

namespace MonitoringBanjir.Services
{
    /// <summary>
    /// Implementasi Native C# untuk K-Means Clustering Algorithm.
    /// Membagi data ke dalam k klaster untuk menemukan pola tersembunyi.
    /// K-Means digunakan untuk mendeteksi 'Cluster Risiko Banjir' 
    /// berdasarkan tinggi air dan debit air.
    /// </summary>
    public class KMeansEngine
    {
        public class DataPoint
        {
            public double X { get; set; } // Tinggi Air
            public double Y { get; set; } // Curah Hujan
            public int ClusterId { get; set; }

            public DataPoint(double x, double y)
            {
                X = x; Y = y; ClusterId = 0;
            }
        }

        private List<DataPoint> centroids;
        private List<DataPoint> dataset;
        private int k;

        public KMeansEngine(int clusters = 3)
        {
            k = clusters;
            centroids = new List<DataPoint>();
            dataset = new List<DataPoint>();
            SeedDummyData();
        }

        /// <summary>
        /// Memberikan sekumpulan data latih sebaran sensor.
        /// </summary>
        private void SeedDummyData()
        {
            // Dummy data (Tinggi Air, Hujan) untuk clustering awal
            dataset.Add(new DataPoint(40, 2));
            dataset.Add(new DataPoint(50, 5));
            dataset.Add(new DataPoint(60, 3));
            
            dataset.Add(new DataPoint(130, 20));
            dataset.Add(new DataPoint(150, 15));
            dataset.Add(new DataPoint(160, 25));

            dataset.Add(new DataPoint(250, 45));
            dataset.Add(new DataPoint(270, 50));
            dataset.Add(new DataPoint(290, 40));

            Train();
        }

        private double EuclideanDistance(DataPoint p1, DataPoint p2)
        {
            return Math.Sqrt(Math.Pow(p1.X - p2.X, 2) + Math.Pow(p1.Y - p2.Y, 2));
        }

        /// <summary>
        /// Melatih (Training) algoritma K-Means untuk menemukan pusat klaster (Centroid)
        /// menggunakan dataset yang ada.
        /// </summary>
        public void Train()
        {
            if (dataset.Count < k) return;

            // Inisialisasi K centroid secara acak (Forgy Method simpel)
            centroids.Clear();
            centroids.Add(new DataPoint(50, 5));    // Perkiraan Cluster Aman
            centroids.Add(new DataPoint(150, 20));  // Perkiraan Cluster Siaga
            centroids.Add(new DataPoint(270, 45));  // Perkiraan Cluster Bahaya

            bool changed = true;
            int maxIter = 100;
            int iter = 0;

            while (changed && iter < maxIter)
            {
                changed = false;
                iter++;

                // 1. Assignment Step (Tetapkan data ke centroid terdekat)
                foreach (var point in dataset)
                {
                    double minDst = double.MaxValue;
                    int bestCluster = 0;

                    for (int i = 0; i < k; i++)
                    {
                        double dst = EuclideanDistance(point, centroids[i]);
                        if (dst < minDst)
                        {
                            minDst = dst;
                            bestCluster = i;
                        }
                    }

                    if (point.ClusterId != bestCluster)
                    {
                        point.ClusterId = bestCluster;
                        changed = true;
                    }
                }

                // 2. Update Step (Pindahkan centroid ke rata-rata poin di klaster tsb)
                for (int i = 0; i < k; i++)
                {
                    var clusterPoints = dataset.Where(p => p.ClusterId == i).ToList();
                    if (clusterPoints.Count > 0)
                    {
                        double avgX = clusterPoints.Average(p => p.X);
                        double avgY = clusterPoints.Average(p => p.Y);
                        centroids[i].X = avgX;
                        centroids[i].Y = avgY;
                    }
                }
            }
        }

        /// <summary>
        /// Memprediksi kondisi data saat ini masuk ke klaster (kelompok) mana.
        /// Memberikan deskripsi awam tentang sifat klaster tersebut.
        /// </summary>
        public string PredictCluster(double waterLevel, double rainfall)
        {
            var newData = new DataPoint(waterLevel, rainfall);
            double minDst = double.MaxValue;
            int bestCluster = 0;

            for (int i = 0; i < k; i++)
            {
                double dst = EuclideanDistance(newData, centroids[i]);
                if (dst < minDst)
                {
                    minDst = dst;
                    bestCluster = i;
                }
            }

            // Menganalisis karakter cluster berdasarkan centroidnya
            string clusterDesc = "";
            var center = centroids[bestCluster];

            if (center.X > 200 && center.Y > 30) 
                clusterDesc = "Klaster C (Zona Kritis & Genangan Tinggi)";
            else if (center.X > 100) 
                clusterDesc = "Klaster B (Zona Rawan Sedang)";
            else 
                clusterDesc = "Klaster A (Zona Stabil)";

            return $"Analisis K-Means:\nData anda memiliki kemiripan dengan {clusterDesc}. (Terdekat ke pusat klaster Air: {center.X:F0}cm, Hujan: {center.Y:F0}mm/h)";
        }
    }
}
