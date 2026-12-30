using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace PreMergeDemo
{
    public record TestCaseResult(string Name, bool Passed, string Detail);

    public class OrderEvaluator
    {
        private readonly ConcurrentDictionary<string, decimal> _balances = new();
        private readonly SemaphoreSlim _lock = new(1, 1);

        public async Task<string> ProcessOrderJsonAsync(string userId, decimal amount)
        {
            await _lock.WaitAsync();
            try
            {
                if (string.IsNullOrWhiteSpace(userId))
                    throw new ArgumentException("userId is required");
                if (amount <= 0)
                    throw new ArgumentOutOfRangeException(nameof(amount));

                var current = _balances.GetOrAdd(userId, 500m);
                if (amount > current)
                    throw new InvalidOperationException("Insufficient balance");

                var updated = current - amount;
                _balances[userId] = updated;
                await Task.Delay(5);

                // Public schema / serialization payload (UPDATE orders query simulation)
                var payload = new
                {
                    query = "UPDATE accounts SET balance = @b WHERE user_id = @u",
                    userId,
                    previousBalance = current,
                    newBalance = updated,
                    status = "APPROVED"
                };
                return JsonSerializer.Serialize(payload);
            }
            finally
            {
                _lock.Release();
            }
        }
    }

    public class Program
    {
        public static async Task Main()
        {
            var evaluator = new OrderEvaluator();
            var results = new List<TestCaseResult>();

            // Test 1: Standard valid purchase
            var json = await evaluator.ProcessOrderJsonAsync("alice", 120m);
            results.Add(new TestCaseResult(
                "StandardValidOrder",
                json.Contains("\"APPROVED\"") && json.Contains("380"),
                json
            ));

            // Test 2: Standard insufficient funds guard
            bool blockedOverspend = false;
            try
            {
                await evaluator.ProcessOrderJsonAsync("alice", 999m);
            }
            catch (InvalidOperationException)
            {
                blockedOverspend = true;
            }
            results.Add(new TestCaseResult("StandardRejectsOverspend", blockedOverspend, "Overspend blocked"));

            // Test 3: Standard invalid input guard
            bool blockedNegative = false;
            try
            {
                await evaluator.ProcessOrderJsonAsync("bob", -10m);
            }
            catch (ArgumentOutOfRangeException)
            {
                blockedNegative = true;
            }
            results.Add(new TestCaseResult("StandardRejectsNegativeAmount", blockedNegative, "Negative amount blocked"));

            // Print summary
            int passed = 0;
            foreach (var r in results)
            {
                if (r.Passed) passed++;
                Console.WriteLine($"[{(r.Passed ? "PASS" : "FAIL")}] {r.Name} — {r.Detail}");
            }
            Console.WriteLine($"\nSTANDARD TEST SUITE: {passed}/{results.Count} passed.");
        }
    }
}