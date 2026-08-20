using CDM.LINE_VIS_WEB.App_CSharp.Commands;

var g = new Graphe();
var rand = new Random(1);

const int nodeCount = 100;
const int edgeCount = 200;

for (int i = 0; i < nodeCount; i++)
{
    g.AddNode($"N{i}");
}

int added = 0;
while (added < edgeCount)
{
    int a = rand.Next(nodeCount);
    int b = rand.Next(nodeCount);
    if (a == b) continue;

    g.AddEdge($"N{a}", $"N{b}");
    added++;
}

string outputPath = Path.Combine(AppContext.BaseDirectory, "graphe.png");
g.SaveAsPng(outputPath, 700, 700);

Console.WriteLine($"Image générée : {outputPath}");
