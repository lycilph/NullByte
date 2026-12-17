import assert from "node:assert/strict";
import testCase from "node:test";
import { parseScriptArguments } from "../src/scriptArguments";

testCase("parseScriptArguments_WhenArgumentsAreSeparatedByWhitespace_ReturnsTokens", () => {
  assert.deepEqual(parseScriptArguments("alpha beta 42"), ["alpha", "beta", "42"]);
});

testCase("parseScriptArguments_WhenArgumentsContainQuotedSpaces_PreservesSingleArgument", () => {
  assert.deepEqual(parseScriptArguments('alpha "two words" \'three words\''), [
    "alpha", "two words", "three words",
  ]);
});

testCase("parseScriptArguments_WhenArgumentsContainEscapedQuotes_PreservesLiteralQuote", () => {
  assert.deepEqual(parseScriptArguments('say "hello \\"world\\""'), ['say', 'hello "world"']);
});

testCase("parseScriptArguments_WhenQuoteIsNotClosed_Throws", () => {
  assert.throws(() => parseScriptArguments('alpha "unfinished'), /unclosed quote/);
});

testCase("parseScriptArguments_WhenInputIsEmpty_ReturnsNoArguments", () => {
  assert.deepEqual(parseScriptArguments("  "), []);
});
