using Abstracciones.Excepciones;
using Abstracciones.ML;
using Microsoft.Extensions.Logging;
using Microsoft.ML;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;

namespace Flujo.ML
{

    public sealed class SalidaBinaria
    {
        public float Probability { get; set; }
    }

    public sealed class FilaEvaluacion
    {

        public bool Exito { get; set; }
        public bool PredictedLabel { get; set; }
        public float Probability { get; set; }

    }


    public class ModeloAdopcionMlNet: IModeloAdopcion
    {

        private const int Semilla = 42;
        private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

        private sealed record Estado(ITransformer Modelo, ModeloInfo Info);

        private readonly MLContext _ml = new(seed: Semilla);
        private readonly string _rutaModelo;
        private readonly string _rutaMeta;
        private readonly ILogger<ModeloAdopcionMlNet> _log;
        private readonly object _candado = new();
        private volatile Estado? _estado;

        public ModeloInfo? Info => _estado?.Info;

        public ModeloAdopcionMlNet(string carpeta, ILogger<ModeloAdopcionMlNet> log)
        {
            Directory.CreateDirectory(carpeta);
            _rutaModelo = Path.Combine(carpeta, "adopcion-model.zip");
            _rutaMeta = Path.Combine(carpeta, "adopcion-model.json");
            _log = log;
            Cargar();
        }

        public (float Probabilidad, ModeloInfo Info) Predecir(AdopcionFeatures f)
        {
            var e = _estado ?? throw new InvalidOperationException("No hay un modelo entrenado.");
            return (Puntuar(e.Modelo, new[] { AdopcionDato.Desde(f) })[0], e.Info);
        }

        public ModeloInfo Entrenar(IReadOnlyList<AdopcionDato> datos, string origen)
        {
            if (!Monitor.TryEnter(_candado))
                throw new ConflictoException("Ya hay un entrenamiento en curso.");
            try
            {
                var etiqueta = nameof(AdopcionDato.Exito);
                var todo = _ml.Data.LoadFromEnumerable(datos);
                var split = _ml.Data.TrainTestSplit(todo, testFraction: 0.2, seed: Semilla);
                var pre = Preprocesado();


                var candidatos = new (string Nombre, IEstimator<ITransformer> Trainer)[]
                {
                    ("SdcaLogisticRegression", _ml.BinaryClassification.Trainers.SdcaLogisticRegression(etiqueta, "Features")),
                    ("FastTree", _ml.BinaryClassification.Trainers.FastTree(etiqueta, "Features",
                        numberOfLeaves: 8, numberOfTrees: 100, minimumExampleCountPerLeaf: 10, learningRate: 0.1))
                };


                ITransformer? mejorModelo = null;
                MetricasModelo? mejorMetricas = null;
                (string Nombre, IEstimator<ITransformer> Trainer) mejor = default;

                foreach (var c in candidatos)
                {
                    var modelo = pre.Append(c.Trainer).Fit(split.TrainSet);
                    var m = Evaluar(modelo, split.TestSet);
                    _log.LogInformation("Candidato {Algoritmo}: AUC={Auc} RecallDevuelta={Rec}", c.Nombre, m.Auc, m.RecallDevuelta);
                    if (mejorMetricas is null || m.Auc > mejorMetricas.Auc)
                    { mejorModelo = modelo; mejorMetricas = m; mejor = c; }
                }

                // Importancias y métricas salen del modelo entrenado SOLO con el 80%...
                var importancias = Importancias(mejorModelo!, split.TestSet);

                // ...y el modelo que se despliega se reajusta con el 100% de los datos.
                var final = pre.Append(mejor.Trainer).Fit(todo);

                var filasPrueba = (int)(mejorMetricas!.Matriz.ExitoPredichoExito + mejorMetricas.Matriz.ExitoPredichoDevuelta
                                      + mejorMetricas.Matriz.DevueltaPredichaExito + mejorMetricas.Matriz.DevueltaPredichaDevuelta);
                var info = new ModeloInfo(
                    Version: DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"),
                    EntrenadoEnUtc: DateTime.UtcNow,
                    Origen: origen,
                    Algoritmo: mejor.Nombre ?? "Desconocido",
                    FilasEntrenamiento: datos.Count - filasPrueba,
                    FilasPrueba: filasPrueba,
                    TasaExito: Math.Round(datos.Count(d => d.Exito) / (double)datos.Count, 4),
                    Metricas: mejorMetricas,
                    Importancias: importancias);

                Guardar(final, todo.Schema, info);
                _estado = new Estado(final, info);
                return info;
            }
            finally { Monitor.Exit(_candado); }
        }

        private IEstimator<ITransformer> Preprocesado() =>
            _ml.Transforms.Categorical.OneHotEncoding("TamanioEnc", nameof(AdopcionDato.Tamanio))
                .Append(_ml.Transforms.Categorical.OneHotEncoding("EsterilizadoEnc", nameof(AdopcionDato.Esterilizado)))
                .Append(_ml.Transforms.Categorical.OneHotEncoding("ViviendaEnc", nameof(AdopcionDato.TipoVivienda)))
                .Append(_ml.Transforms.Concatenate("Features", "TamanioEnc", "EsterilizadoEnc", "ViviendaEnc",
                    nameof(AdopcionDato.EdadAnimalMeses), nameof(AdopcionDato.ExperienciaPrevia), nameof(AdopcionDato.HayNinos),
                    nameof(AdopcionDato.CantidadOtrasMascotas), nameof(AdopcionDato.HorasFueraDeCasa)))
                .Append(_ml.Transforms.NormalizeMinMax("Features"));

        private float[] Puntuar(ITransformer modelo, IReadOnlyList<AdopcionDato> filas)
        {
            var salida = modelo.Transform(_ml.Data.LoadFromEnumerable(filas));
            return _ml.Data.CreateEnumerable<SalidaBinaria>(salida, reuseRowObject: false)
                .Select(s => s.Probability).ToArray();
        }

        private MetricasModelo Evaluar(ITransformer modelo, IDataView prueba)
        {
            var filas = _ml.Data.CreateEnumerable<FilaEvaluacion>(modelo.Transform(prueba), reuseRowObject: false).ToList();
            int tp = 0, fn = 0, fp = 0, tn = 0;   // "positivo" = éxito
            foreach (var f in filas)
            {
                if (f.Exito) { if (f.PredictedLabel) tp++; else fn++; }
                else { if (f.PredictedLabel) fp++; else tn++; }
            }
            static double Div(double a, double b) => b == 0 ? 0 : Math.Round(a / b, 4);
            var precE = Div(tp, tp + fp); var recE = Div(tp, tp + fn);
            var auc = Auc(filas.Select(f => f.Probability).ToArray(), filas.Select(f => f.Exito).ToArray());

            return new MetricasModelo(
                Auc: Math.Round(auc, 4),
                Accuracy: Div(tp + tn, filas.Count),
                AccuracyBase: Div(Math.Max(tp + fn, fp + tn), filas.Count),   // lo que logra quien siempre predice la clase mayoritaria
                PrecisionExito: precE, RecallExito: recE,
                F1Exito: precE + recE == 0 ? 0 : Math.Round(2 * precE * recE / (precE + recE), 4),
                PrecisionDevuelta: Div(tn, tn + fn), RecallDevuelta: Div(tn, tn + fp),
                Matriz: new MatrizConfusion(tp, fn, fp, tn));
        }

        // Importancia por permutación: cuánto cae el AUC al barajar una variable en el set de prueba.
        private List<ImportanciaVariable> Importancias(ITransformer modelo, IDataView prueba)
        {
            var filas = _ml.Data.CreateEnumerable<AdopcionDato>(prueba, reuseRowObject: false).ToList();
            var y = filas.Select(f => f.Exito).ToArray();
            var aucBase = Auc(Puntuar(modelo, filas), y);
            var rng = new Random(Semilla);

            var variables = new (string Nombre, Func<AdopcionDato, object> Get, Action<AdopcionDato, object> Set)[]
            {
                ("EdadAnimalMeses", f => f.EdadAnimalMeses, (f, v) => f.EdadAnimalMeses = (float)v),
                ("Tamanio", f => f.Tamanio, (f, v) => f.Tamanio = (string)v),
                ("Esterilizado", f => f.Esterilizado, (f, v) => f.Esterilizado = (string)v),
                ("TipoVivienda", f => f.TipoVivienda, (f, v) => f.TipoVivienda = (string)v),
                ("ExperienciaPrevia", f => f.ExperienciaPrevia, (f, v) => f.ExperienciaPrevia = (float)v),
                ("HayNinos", f => f.HayNinos, (f, v) => f.HayNinos = (float)v),
                ("CantidadOtrasMascotas", f => f.CantidadOtrasMascotas, (f, v) => f.CantidadOtrasMascotas = (float)v),
                ("HorasFueraDeCasa", f => f.HorasFueraDeCasa, (f, v) => f.HorasFueraDeCasa = (float)v),
            };

            const int repeticiones = 5;
            var resultado = new List<ImportanciaVariable>();
            foreach (var v in variables)
            {
                double caida = 0;
                for (int r = 0; r < repeticiones; r++)
                {
                    var barajados = filas.Select(f => v.Get(f)).OrderBy(_ => rng.Next()).ToArray();
                    var permutadas = filas.Select((f, i) =>
                    {
                        var c = AdopcionDato.Desde(f, f.Exito);
                        v.Set(c, barajados[i]);
                        return c;
                    }).ToList();
                    caida += aucBase - Auc(Puntuar(modelo, permutadas), y);
                }
                resultado.Add(new ImportanciaVariable(v.Nombre, Math.Round(caida / repeticiones, 4)));
            }
            return resultado.OrderByDescending(x => x.CaidaAuc).ToList();
        }

        // AUC por Mann-Whitney con rangos promedio para empates.
        private static double Auc(float[] prob, bool[] y)
        {
            var idx = Enumerable.Range(0, prob.Length).OrderBy(i => prob[i]).ToArray();
            double sumaRangosPos = 0; long nPos = 0;
            for (int i = 0; i < idx.Length;)
            {
                int j = i;
                while (j + 1 < idx.Length && prob[idx[j + 1]] == prob[idx[i]]) j++;
                double rangoMedio = (i + j) / 2.0 + 1;
                for (int k = i; k <= j; k++) if (y[idx[k]]) { sumaRangosPos += rangoMedio; nPos++; }
                i = j + 1;
            }
            long nNeg = prob.Length - nPos;
            if (nPos == 0 || nNeg == 0) return double.NaN;
            return (sumaRangosPos - nPos * (nPos + 1) / 2.0) / ((double)nPos * nNeg);
        }

        private void Guardar(ITransformer modelo, DataViewSchema esquema, ModeloInfo info)
        {
            var tmpM = _rutaModelo + ".tmp"; var tmpJ = _rutaMeta + ".tmp";
            _ml.Model.Save(modelo, esquema, tmpM);
            File.WriteAllText(tmpJ, JsonSerializer.Serialize(info, Json));
            File.Move(tmpM, _rutaModelo, overwrite: true);
            File.Move(tmpJ, _rutaMeta, overwrite: true);
        }

        private void Cargar()
        {
            if (!File.Exists(_rutaModelo) || !File.Exists(_rutaMeta)) return;
            try
            {
                var modelo = _ml.Model.Load(_rutaModelo, out _);
                var info = JsonSerializer.Deserialize<ModeloInfo>(File.ReadAllText(_rutaMeta))!;
                _estado = new Estado(modelo, info);
                _log.LogInformation("Modelo {Version} cargado ({Origen}).", info.Version, info.Origen);
            }
            catch (Exception ex) { _log.LogError(ex, "No se pudo cargar el modelo guardado; habrá que reentrenar."); }
        }

    }
}
