using System;
using MetacriticScore.Core;
using Playnite.SDK;

namespace MetacriticScore.Plugin.Adapters
{
    internal sealed class PlayniteLog : IPluginLog
    {
        private readonly ILogger logger;

        public PlayniteLog(ILogger logger)
        {
            this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public void Debug(string message) => logger.Debug(message);

        public void Info(string message) => logger.Info(message);

        public void Warn(string message) => logger.Warn(message);

        public void Error(string message) => logger.Error(message);

        public void Error(Exception exception, string message) => logger.Error(exception, message);
    }
}
