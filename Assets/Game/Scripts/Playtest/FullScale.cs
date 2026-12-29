using System;
using System.Reflection;
using UnityEngine.Rendering;

namespace SpeedRunner.Playtest
{
    /// <summary>
    /// While it is open the pipeline draws at the full size of the target, whatever render scale the quality level has. A still picture of
    /// the interface needs it, because on the phone the interface is never scaled down. This assembly does not know the pipeline, so the
    /// property is found by its name.
    /// </summary>
    public sealed class FullScale : IDisposable
    {
        private readonly RenderPipelineAsset _pipeline = GraphicsSettings.currentRenderPipeline;
        private readonly PropertyInfo _scale;
        private readonly object _before;

        /// <summary>Sets the render scale to 1.</summary>
        public FullScale()
        {
            _scale = _pipeline != null ? _pipeline.GetType().GetProperty("renderScale") : null;
            if (_scale != null)
            {
                _before = _scale.GetValue(_pipeline);
                _scale.SetValue(_pipeline, 1f);
            }
        }

        /// <summary>Sets the render scale back.</summary>
        public void Dispose()
        {
            _scale?.SetValue(_pipeline, _before);
        }
    }
}
