using NLog;
using System;
using System.Runtime.CompilerServices; // 為了抓取呼叫來源的檔名與行號
namespace NLogLibrary1
{
    public static class LogHelper
	{
		// 取得當前的 NLog 實體
		private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

		// 這裡可以針對你的需求封裝，比如 Info, Error, Debug
		public static void Info(string message)
		{
			_logger.Info(message);
		}

		public static void Error(string message, Exception ex = null)
		{
			if (ex != null)
			{
				_logger.Error(ex, message);
			}
			else
			{
				_logger.Error(message);
			}
		}

		// 進階技巧：如果你想知道是哪個 class 呼叫的，NLog 會自動抓，
		// 但如果你包了一層，有時候需要手動指定 Logger 名稱
		public static void LogBySource(string message, [CallerMemberName] string memberName = "")
		{
			_logger.Info($"[{memberName}] {message}");
		}
	}
}
