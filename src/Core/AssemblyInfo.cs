using System.Runtime.CompilerServices;

// The existing Unity consumers/tests lived in predefined assemblies before extraction.
[assembly: InternalsVisibleTo("Assembly-CSharp")]
[assembly: InternalsVisibleTo("Assembly-CSharp-Editor")]
[assembly: InternalsVisibleTo("MeowDoku.Parity")]
