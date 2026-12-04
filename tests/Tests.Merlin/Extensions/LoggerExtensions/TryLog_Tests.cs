// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Microsoft.Extensions.Logging;
using Wrap;

namespace Merlin.Extensions.LoggerExtensions_Tests;

public class TryLog_Tests
{
	private sealed class LoggerException : Exception;

	/// <summary>
	/// Records what is logged and the scopes open when each entry is written, and throws from whichever members
	/// it is told to.
	/// </summary>
	private sealed class TestLogger : ILogger
	{
		public sealed record class Entry(LogLevel Level, Exception? Exception, string Message, IReadOnlyList<object> Scopes);

		private readonly List<object> open = [];

		public bool ThrowFromIsEnabled { get; init; }

		public bool ThrowFromBeginScope { get; init; }

		public bool ThrowFromLog { get; init; }

		public List<Entry> Entries { get; } = [];

		public int OpenScopes =>
			open.Count;

		public bool IsEnabled(LogLevel logLevel) =>
			ThrowFromIsEnabled ? throw new LoggerException() : true;

		public IDisposable BeginScope<TState>(TState state) where TState : notnull
		{
			if (ThrowFromBeginScope)
			{
				throw new LoggerException();
			}

			open.Add(state);
			return new Scope(() => open.Remove(state));
		}

		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
		{
			if (ThrowFromLog)
			{
				throw new LoggerException();
			}

			Entries.Add(new(logLevel, exception, formatter(state, exception), [.. open]));
		}

		private sealed class Scope(Action dispose) : IDisposable
		{
			public void Dispose() => dispose();
		}
	}

	/// <summary>
	/// A failure arg whose <see cref="object.ToString"/> throws, so formatting the log message throws.
	/// </summary>
	private sealed class ThrowingToString
	{
		public override string ToString() =>
			throw new InvalidOperationException("ToString is broken.");
	}

	public class Logging
	{
		[Fact]
		public void Logs_As_Log_Does()
		{
			// Arrange
			var (name, number) = (Rnd.Str, Rnd.Int);
			var failure = R.Fail("Value {Name} is not {Number}.", name, number).WithContext(Rnd.Str, Rnd.Str);
			var expected = new TestLogger();
			var actual = new TestLogger();
			expected.Log(failure);

			// Act
			actual.TryLog(failure);

			// Assert
			var e = Assert.Single(expected.Entries);
			var a = Assert.Single(actual.Entries);
			Assert.Equal(e.Level, a.Level);
			Assert.Same(e.Exception, a.Exception);
			Assert.Equal(e.Message, a.Message);
			Assert.Equal(e.Scopes, a.Scopes);
		}

		[Fact]
		public void Passes_Exception()
		{
			// Arrange
			var logger = new TestLogger();
			var exception = new InvalidOperationException(Rnd.Str);

			// Act
			logger.TryLog(new Failure(exception));

			// Assert
			Assert.Same(exception, Assert.Single(logger.Entries).Exception);
		}
	}

	public class Throwing_Logger
	{
		[Fact]
		public void Ignores_Exception_From_IsEnabled()
		{
			// Arrange
			var logger = new TestLogger { ThrowFromIsEnabled = true };

			// Act
			var result = Record.Exception(() => logger.TryLog(R.Fail(Rnd.Str)));

			// Assert
			Assert.Null(result);
		}

		[Fact]
		public void Ignores_Exception_From_BeginScope()
		{
			// Arrange
			var logger = new TestLogger { ThrowFromBeginScope = true };

			// Act
			var result = Record.Exception(() => logger.TryLog(R.Fail(Rnd.Str).WithContext(Rnd.Str, Rnd.Str)));

			// Assert
			Assert.Null(result);
		}

		[Fact]
		public void Ignores_Exception_From_Log()
		{
			// Arrange
			var logger = new TestLogger { ThrowFromLog = true };

			// Act
			var result = Record.Exception(() => logger.TryLog(R.Fail(Rnd.Str)));

			// Assert
			Assert.Null(result);
		}

		[Fact]
		public void Ignores_Exception_From_Formatting_Arg()
		{
			// Arrange
			var logger = new TestLogger();

			// Act
			var result = Record.Exception(() => logger.TryLog(R.Fail("Value {Thing} is broken.", new ThrowingToString())));

			// Assert
			Assert.Null(result);
			Assert.Empty(logger.Entries);
		}

		[Fact]
		public void Closes_Scope_When_Log_Throws()
		{
			// Arrange
			var logger = new TestLogger { ThrowFromLog = true };

			// Act
			logger.TryLog(R.Fail(Rnd.Str).WithContext(Rnd.Str, Rnd.Str));

			// Assert
			Assert.Equal(0, logger.OpenScopes);
		}
	}
}
