# Data Structures and Algorithms: Flowline-launcher

This file uses code from branch `main` of this repository.
The generator scanned the code and found the examples below. Each example shows where, when, why, how, a test, the impact, and the pros and cons.
All text uses ASD-STE100 Simplified Technical English.

Code files scanned: 0. Languages: no code files.

## Summary

| Item | Found | Main file |
|------|-------|-----------|
| (none) | 0 | - |

## Found in this repository

NOTE: The generator found no items of this topic in the code on this branch.

## Not used yet in this repository

| Item | Consider it when |
|------|------------------|
| List<T> (dynamic array) | Use it for an ordered list that you read by index or loop over. |
| Dictionary<TKey,TValue> (hash map) | Use it when you find items by a key many times. |
| HashSet<T> (unique set) | Use it to keep unique values or to check 'is this value present?' fast. |
| Queue<T> (first in, first out) | Use it to process items in arrival order, or for breadth-first search. |
| Stack<T> (last in, first out) | Use it for undo, back navigation, or depth-first search. |
| PriorityQueue<T,P> (heap) | Use it when you always need the smallest (or highest priority) item next. |
| Concurrent collections / Channel<T> | Use them when many threads read and write the same collection. |
| Sorted collections | Use them when you need items in key order all the time. |
| Array (fixed size) | Use an array when the size does not change. |
| Span<T> / Memory<T> / stackalloc | Use them in hot paths to read slices without copies. |
| StringBuilder | Use it when you join many strings in a loop. |
| Sorting (Sort / OrderBy) | Use it to put data in order for display or for binary search. |
| Binary search | Use it to find a value in sorted data. |
| LINQ queries | Use LINQ for clear filter, map, and group code. |
| Cache (memoization) | Use a cache when the same result is asked for many times. |
| Hashing (SHA-256 etc.) | Use a hash to check integrity or to make a fixed-size key. |
| Random / shuffle | Use random numbers for games, sampling, and shuffles. |
| Map / Set (JavaScript) | Use Map/Set for keyed or unique data. |
| Array methods (JavaScript) | Use array methods to transform lists. |
| dict / set / deque (Python) | Use dict/set for O(1) lookups, deque for queues, heapq for priority. |

---

## Reference (general rules)

The rules below apply to all repositories.


This file helps you select the correct data structure and algorithm.
Big-O gives the time cost as the data size (n) increases.

### Select a data structure

| Need | .NET type | Find | Add | Remove |
|------|-----------|------|-----|--------|
| Ordered list, index access | `List<T>` | O(n) | O(1)* | O(n) |
| Fast find by key | `Dictionary<TKey,TValue>` | O(1) | O(1) | O(1) |
| Unique values | `HashSet<T>` | O(1) | O(1) | O(1) |
| Sorted by key | `SortedDictionary<TKey,TValue>` | O(log n) | O(log n) | O(log n) |
| First in, first out | `Queue<T>` | - | O(1) | O(1) |
| Last in, first out | `Stack<T>` | - | O(1) | O(1) |
| Smallest item first | `PriorityQueue<T,TPriority>` | O(1) peek | O(log n) | O(log n) |
| Many threads | `ConcurrentDictionary`, `Channel<T>` | O(1) | O(1) | O(1) |
| Data that does not change | `FrozenDictionary`, `ImmutableArray<T>` | O(1) | - | - |

*Amortized.

### Rules

1. Use `Dictionary` or `HashSet` when you search by key in a loop.
2. Do not call `List.Contains()` inside a loop on large data. This gives O(n²).
3. Set the capacity when you know the size: `new List<T>(count)`.
4. Use `Span<T>` and `Memory<T>` to process slices without copies.
5. Use `StringBuilder` to join many strings in a loop.

### Common algorithms

| Problem | Algorithm | Cost |
|---------|-----------|------|
| Sort | `Array.Sort` / `List.Sort` (introsort) | O(n log n) |
| Search in sorted data | Binary search (`Array.BinarySearch`) | O(log n) |
| Shortest path, no weights | Breadth-first search | O(V + E) |
| Shortest path, weights | Dijkstra with `PriorityQueue` | O((V + E) log V) |
| Dependency order | Topological sort | O(V + E) |
| Repeated sub-problems | Dynamic programming with a cache | depends |
| Range sums | Prefix sum array | O(1) per query |
| Window over a sequence | Sliding window, two pointers | O(n) |

### Database rules

1. Add an index for each column in a frequent `WHERE` or `JOIN`.
2. Do not run a query inside a loop (N+1 problem).
3. Use paging for large lists.
4. Select only the columns that you need.

### Checklist

1. You know the Big-O cost of each loop on large data.
2. Lookups by key use a hash-based type.
3. Queries use indexes and paging.

