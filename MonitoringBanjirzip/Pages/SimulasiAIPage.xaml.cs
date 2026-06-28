using System;
using Microsoft.Maui.Controls;
using MonitoringBanjir.Services;

namespace MonitoringBanjir.Pages
{
    public partial class SimulasiAIPage : ContentPage
    {
        private readonly FuzzyLogicEngine _fuzzyEngine;
        private readonly NeuralNetworkEngine _nnEngine;
        private readonly KMeansEngine _kmeansEngine;

        public SimulasiAIPage(FuzzyLogicEngine fuzzy, NeuralNetworkEngine nn, KMeansEngine kmeans)
        {
            InitializeComponent();
            _fuzzyEngine = fuzzy;
            _nnEngine = nn;
            _kmeansEngine = kmeans;

            // Trigger analisis pertama kali
            UpdateAIAnalysis();
        }

        private void OnSliderValueChanged(object sender, ValueChangedEventArgs e)
        {
            UpdateAIAnalysis();
        }

        private void UpdateAIAnalysis()
        {
            if (WaterLabel == null || RainLabel == null) return;

            double water = WaterSlider.Value;
            double rain = RainSlider.Value;

            // Update Label Text
            WaterLabel.Text = $"{water:F0} cm";
            RainLabel.Text = $"{rain:F0} mm/h";

            // 1. FUZZY LOGIC
            FuzzyResultLabel.Text = _fuzzyEngine.Analyze(water, rain);

            // 2. NEURAL NETWORK
            NNResultLabel.Text = _nnEngine.PredictRiskStatus(water, rain);

            // 3. K-MEANS CLUSTERING
            KMeansResultLabel.Text = _kmeansEngine.PredictCluster(water, rain);
        }

        private async void OnBackClicked(object sender, EventArgs e)
        {
            await Navigation.PopAsync();
        }
    }
}
