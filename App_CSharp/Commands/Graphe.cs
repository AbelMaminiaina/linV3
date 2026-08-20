using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace CDM.LINE_VIS_WEB.App_CSharp.Commands
{
    /// <summary>
    /// Représente un graphe orienté (nœuds + arêtes) et permet de le rendre en image.
    /// Tous les nœuds ont le même style visuel (seul le nom change) et toutes les
    /// arêtes sont orientées et identiques (même style de flèche).
    /// </summary>
    public class Graphe
    {
        private sealed class Node
        {
            public string Id;
            public string Label;
            public float X;
            public float Y;
        }

        private sealed class Edge
        {
            public string Source;
            public string Target;
        }

        private readonly List<Node> _nodes = new List<Node>();
        private readonly List<Edge> _edges = new List<Edge>();
        private readonly Dictionary<string, Node> _index = new Dictionary<string, Node>();

        private static readonly Font LegendFont = new Font(FontFamily.GenericSansSerif, 9f, FontStyle.Regular);
        private static readonly Pen NodeBorderPen = new Pen(Color.FromArgb(60, 60, 60), 1.5f);
        private static readonly Brush NodeFillBrush = new SolidBrush(Color.FromArgb(200, 220, 255));
        private static readonly Brush NodeTextBrush = Brushes.Black;
        private static readonly Pen EdgePen = new Pen(Color.FromArgb(90, 90, 90), 1.5f);

        // Calculés par ComputeLayout en fonction de la densité du graphe,
        // pour rester lisible aussi bien avec 5 que 200 nœuds.
        private float _nodeRadius = 22f;
        private Font _nodeFont = new Font(FontFamily.GenericSansSerif, 9f, FontStyle.Regular);
        private bool _drawLabels = true;

        /// <summary>
        /// Ajoute un nœud au graphe. Si l'identifiant existe déjà, le nœud existant est réutilisé.
        /// </summary>
        public void AddNode(string id, string label = null)
        {
            if (string.IsNullOrEmpty(id))
            {
                throw new ArgumentException("L'identifiant du nœud est requis", nameof(id));
            }

            if (_index.ContainsKey(id))
            {
                return;
            }

            var node = new Node { Id = id, Label = label ?? id };
            _nodes.Add(node);
            _index[id] = node;
        }

        /// <summary>
        /// Ajoute une arête orientée entre deux nœuds existants.
        /// </summary>
        public void AddEdge(string source, string target)
        {
            if (!_index.ContainsKey(source))
            {
                throw new ArgumentException($"Nœud source inconnu : {source}", nameof(source));
            }

            if (!_index.ContainsKey(target))
            {
                throw new ArgumentException($"Nœud cible inconnu : {target}", nameof(target));
            }

            _edges.Add(new Edge { Source = source, Target = target });
        }

        /// <summary>
        /// Calcule la disposition des nœuds avec un algorithme force-directed
        /// (Fruchterman-Reingold) : les nœuds se repoussent entre eux et les
        /// arêtes attirent les nœuds qu'elles relient, jusqu'à convergence.
        /// </summary>
        private void ComputeLayout(int iterations, double width, double height)
        {
            int n = _nodes.Count;
            if (n == 0)
            {
                return;
            }

            const float margin = 50f;
            float w = (float)width - 2 * margin;
            float h = (float)height - 2 * margin;
            if (w < 1) w = 1;
            if (h < 1) h = 1;

            var rand = new Random(42);

            if (n == 1)
            {
                _nodes[0].X = margin + w / 2f;
                _nodes[0].Y = margin + h / 2f;
                return;
            }

            // Position initiale : cercle, pour éviter les superpositions de départ
            float cx = margin + w / 2f;
            float cy = margin + h / 2f;
            float startRadius = Math.Min(w, h) / 2f * 0.8f;
            for (int i = 0; i < n; i++)
            {
                double angle = 2 * Math.PI * i / n;
                _nodes[i].X = cx + (float)(startRadius * Math.Cos(angle));
                _nodes[i].Y = cy + (float)(startRadius * Math.Sin(angle));
            }

            float area = w * h;
            float k = (float)Math.Sqrt(area / n);

            // Rayon des nœuds proportionnel à l'espace disponible par nœud (k),
            // borné pour rester lisible sur les petits comme sur les gros graphes.
            _nodeRadius = Math.Max(4f, Math.Min(22f, k * 0.28f));
            float fontSize = Math.Max(6f, Math.Min(9f, _nodeRadius * 0.45f));
            _nodeFont?.Dispose();
            _nodeFont = new Font(FontFamily.GenericSansSerif, fontSize, FontStyle.Regular);
            // Au-delà d'un certain nombre de nœuds, les labels se chevauchent trop pour rester lisibles.
            _drawLabels = n <= 150;

            var dispX = new float[n];
            var dispY = new float[n];
            float temperature = Math.Min(w, h) / 10f;

            for (int iter = 0; iter < iterations; iter++)
            {
                for (int i = 0; i < n; i++)
                {
                    dispX[i] = 0f;
                    dispY[i] = 0f;
                }

                // Forces de répulsion entre chaque paire de nœuds
                for (int i = 0; i < n; i++)
                {
                    for (int j = i + 1; j < n; j++)
                    {
                        float dx = _nodes[i].X - _nodes[j].X;
                        float dy = _nodes[i].Y - _nodes[j].Y;
                        float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                        if (dist < 0.01f)
                        {
                            dx = (float)(rand.NextDouble() - 0.5) * 0.1f;
                            dy = (float)(rand.NextDouble() - 0.5) * 0.1f;
                            dist = 0.01f;
                        }

                        float repulsive = (k * k) / dist;
                        float fx = (dx / dist) * repulsive;
                        float fy = (dy / dist) * repulsive;

                        dispX[i] += fx;
                        dispY[i] += fy;
                        dispX[j] -= fx;
                        dispY[j] -= fy;
                    }
                }

                // Forces d'attraction le long des arêtes
                foreach (var edge in _edges)
                {
                    if (!_index.TryGetValue(edge.Source, out var n1) || !_index.TryGetValue(edge.Target, out var n2))
                    {
                        continue;
                    }

                    int i = _nodes.IndexOf(n1);
                    int j = _nodes.IndexOf(n2);
                    if (i < 0 || j < 0 || i == j)
                    {
                        continue;
                    }

                    float dx = n1.X - n2.X;
                    float dy = n1.Y - n2.Y;
                    float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (dist < 0.01f) dist = 0.01f;

                    float attractive = (dist * dist) / k;
                    float fx = (dx / dist) * attractive;
                    float fy = (dy / dist) * attractive;

                    dispX[i] -= fx;
                    dispY[i] -= fy;
                    dispX[j] += fx;
                    dispY[j] += fy;
                }

                // Application des déplacements, bornés par la température
                for (int i = 0; i < n; i++)
                {
                    float dx = dispX[i];
                    float dy = dispY[i];
                    float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (dist < 0.01f) dist = 0.01f;

                    float limited = Math.Min(dist, temperature);
                    _nodes[i].X += (dx / dist) * limited;
                    _nodes[i].Y += (dy / dist) * limited;

                    // Contraindre les positions à l'intérieur du cadre
                    _nodes[i].X = Math.Max(margin, Math.Min(margin + w, _nodes[i].X));
                    _nodes[i].Y = Math.Max(margin, Math.Min(margin + h, _nodes[i].Y));
                }

                // Refroidissement linéaire
                temperature *= 0.97f;
            }
        }

        /// <summary>
        /// Dessine une arête orientée entre deux nœuds, avec une pointe de flèche à l'arrivée.
        /// La ligne est raccourcie pour s'arrêter au bord des cercles plutôt qu'à leur centre.
        /// </summary>
        private void DrawArrow(Graphics g, Node n1, Node n2)
        {
            float dx = n2.X - n1.X;
            float dy = n2.Y - n1.Y;
            float dist = (float)Math.Sqrt(dx * dx + dy * dy);
            if (dist < 0.01f)
            {
                return;
            }

            float ux = dx / dist;
            float uy = dy / dist;

            PointF start = new PointF(n1.X + ux * _nodeRadius, n1.Y + uy * _nodeRadius);
            PointF end = new PointF(n2.X - ux * _nodeRadius, n2.Y - uy * _nodeRadius);

            g.DrawLine(EdgePen, start, end);

            float arrowLength = Math.Min(10f, _nodeRadius * 0.6f);
            float arrowWidth = Math.Min(6f, _nodeRadius * 0.4f);

            PointF baseCenter = new PointF(end.X - ux * arrowLength, end.Y - uy * arrowLength);
            PointF perp = new PointF(-uy, ux);

            PointF p1 = new PointF(baseCenter.X + perp.X * arrowWidth / 2f, baseCenter.Y + perp.Y * arrowWidth / 2f);
            PointF p2 = new PointF(baseCenter.X - perp.X * arrowWidth / 2f, baseCenter.Y - perp.Y * arrowWidth / 2f);

            using (var arrowBrush = new SolidBrush(EdgePen.Color))
            {
                g.FillPolygon(arrowBrush, new[] { end, p1, p2 });
            }
        }

        /// <summary>
        /// Dessine un nœud : un cercle plein avec bordure, et son nom centré dessous.
        /// </summary>
        private void DrawNode(Graphics g, Node node)
        {
            float d = _nodeRadius * 2f;
            var rect = new RectangleF(node.X - _nodeRadius, node.Y - _nodeRadius, d, d);

            g.FillEllipse(NodeFillBrush, rect);
            g.DrawEllipse(NodeBorderPen, rect);

            if (!_drawLabels)
            {
                return;
            }

            SizeF textSize = g.MeasureString(node.Label, _nodeFont);
            var textPos = new PointF(node.X - textSize.Width / 2f, node.Y + _nodeRadius + 2f);
            g.DrawString(node.Label, _nodeFont, NodeTextBrush, textPos);
        }

        /// <summary>
        /// Dessine une légende simple en haut à gauche : un cercle pour "Nœud"
        /// et une flèche pour "Arête orientée".
        /// </summary>
        private void DrawLegend(Graphics g, double width)
        {
            const float x = 12f;
            float y = 12f;
            const float boxRadius = 8f;

            // Symbole nœud
            var nodeRect = new RectangleF(x, y, boxRadius * 2, boxRadius * 2);
            g.FillEllipse(NodeFillBrush, nodeRect);
            g.DrawEllipse(NodeBorderPen, nodeRect);
            g.DrawString("Nœud", LegendFont, Brushes.Black, x + boxRadius * 2 + 6f, y - 2f);

            // Symbole arête orientée
            float arrowY = y + boxRadius * 2 + 10f;
            var arrowStart = new PointF(x, arrowY);
            var arrowEnd = new PointF(x + boxRadius * 2, arrowY);
            g.DrawLine(EdgePen, arrowStart, arrowEnd);

            const float arrowLength = 8f;
            const float arrowWidth = 5f;
            var p1 = new PointF(arrowEnd.X - arrowLength, arrowEnd.Y - arrowWidth / 2f);
            var p2 = new PointF(arrowEnd.X - arrowLength, arrowEnd.Y + arrowWidth / 2f);
            using (var arrowBrush = new SolidBrush(EdgePen.Color))
            {
                g.FillPolygon(arrowBrush, new[] { arrowEnd, p1, p2 });
            }

            g.DrawString("Arête orientée", LegendFont, Brushes.Black, x + boxRadius * 2 + 6f, arrowY - 8f);
        }

        /// <summary>
        /// Supprime le fichier de destination s'il existe déjà, pour éviter les
        /// erreurs de verrouillage lors de la réécriture.
        /// </summary>
        private static void DeletePreviousFile(string filePath)
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }

        /// <summary>
        /// Sauvegarde le graphe en image PNG sur disque.
        /// </summary>
        /// <param name="filePath">Chemin du fichier de destination</param>
        /// <param name="width">Largeur de l'image (défaut : 700)</param>
        /// <param name="height">Hauteur de l'image (défaut: 700)</param>
        /// <param name="dpi">Résolution en DPI (défaut : 96)</param>
        public void SaveAsPng(string filePath, double width = 700, double height = 700, int dpi = 96)
        {
            if (string.IsNullOrEmpty(filePath))
            {
                throw new ArgumentException("Le chemin de fichier est requis", nameof(filePath));
            }

            try
            {
                // Supprimer l'ancien fichier s'il existe
                DeletePreviousFile(filePath);

                // Vérifier que le dossier existe et le créer si nécessaire
                string directory = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                // Calculer la disposition du graphe
                ComputeLayout(iterations: 300, width: width, height: height);

                // Créer un bitmap avec System.Drawing (PixelFormat.Format32bppRgb pour compatibilité ASP.NET)
                using (Bitmap bitmap = new Bitmap((int)width, (int)height, PixelFormat.Format32bppRgb))
                using (Graphics g = Graphics.FromImage(bitmap))
                {
                    // Configuration pour une meilleure qualité
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    g.Clear(Color.White);

                    bitmap.SetResolution(dpi, dpi);

                    // Dessiner les arêtes
                    foreach (var edge in _edges)
                    {
                        if (_index.TryGetValue(edge.Source, out var n1) && _index.TryGetValue(edge.Target, out var n2))
                        {
                            DrawArrow(g, n1, n2);
                        }
                    }

                    // Dessiner les nœuds
                    foreach (var node in _nodes)
                    {
                        DrawNode(g, node);
                    }

                    // Dessiner la légende
                    DrawLegend(g, width);

                    // Sauvegarder l'image
                    bitmap.Save(filePath, ImageFormat.Png);
                }
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Échec de la sauvegarde du graphe en PNG : {ex.Message}", ex);
            }
        }

        /// <summary>
        /// Sauvegarde le graphe en image JPEG directement dans un Stream
        /// (préférable en contexte web : pas d'écriture disque, plus stable que le PNG avec GDI+).
        /// </summary>
        /// <param name="stream">Stream de destination (ex: Response.OutputStream)</param>
        /// <param name="width">Largeur de l'image (défaut : 700)</param>
        /// <param name="height">Hauteur de l'image (défaut : 700)</param>
        public void SaveAsPng(Stream stream, double width = 700, double height = 700)
        {
            if (stream == null)
            {
                throw new ArgumentNullException(nameof(stream));
            }

            try
            {
                // Calculer la disposition du graphe
                ComputeLayout(iterations: 300, width: width, height: height);

                // Créer un bitmap avec System.Drawing (PixelFormat.Format32bppRgb pour compatibilité ASP.NET)
                using (Bitmap bitmap = new Bitmap((int)width, (int)height, PixelFormat.Format32bppRgb))
                using (Graphics g = Graphics.FromImage(bitmap))
                {
                    // Configuration pour une meilleure qualité
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    g.Clear(Color.White);

                    // Dessiner les arêtes
                    foreach (var edge in _edges)
                    {
                        if (_index.TryGetValue(edge.Source, out var n1) && _index.TryGetValue(edge.Target, out var n2))
                        {
                            DrawArrow(g, n1, n2);
                        }
                    }

                    // Dessiner les nœuds
                    foreach (var node in _nodes)
                    {
                        DrawNode(g, node);
                    }

                    // Dessiner la légende
                    DrawLegend(g, width);

                    // Sauvegarder l'image dans le stream en JPEG (plus stable que PNG)
                    bitmap.Save(stream, ImageFormat.Jpeg);
                }
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Échec de la sauvegarde du graphe en JPEG: {ex.Message}", ex);
            }
        }
    }
}
