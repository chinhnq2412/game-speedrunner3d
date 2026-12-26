namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// The two calls that build and photograph the game, so that a batch needs two starts of the Editor and not eight. Every
    /// step inside logs its own "[SpeedRunner] name: done" or "FAILED" and ends a batch run with code 2 when it fails.
    /// </summary>
    /// <remarks>
    /// Start BuildAll in batch mode; it may be followed by -quit. Start CaptureAll in batch mode with a graphics device and without
    /// -quit: it ends the Editor by itself.
    /// </remarks>
    public static class U1Batch
    {
        /// <summary>
        /// Settings, import of the art, shaders, the floor lab, the prefabs with the world, and the audit of it all. The scenes are
        /// saved before the audit runs, so they can be looked at even when it finds a fault. Editor main thread only.
        /// </summary>
        public static void BuildAll()
        {
            ProjectSetup.Apply();
            ArtImport.All();
            ShaderCheck.Run();
            FloorLabBuilder.Build();
            WorldBuilder.BuildWorld();
            Audit.Run();
        }

        /// <summary>
        /// The shaders once more, because a broken one shows only as pink, and all pictures. It returns at once; the pictures follow in
        /// Play Mode, and then the Editor ends. Editor main thread only.
        /// </summary>
        public static void CaptureAll()
        {
            ShaderCheck.Run();
            Capture.Run();
        }
    }
}
