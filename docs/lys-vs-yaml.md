Lys vs. YAML – A comparison
===========================

Lys is like YAML, simplified, hence the name. It is mostly a subset of YAML 1.2.2: a typical Lys document can be understood by a YAML parser, but not every YAML document is valid Lys. A few Lys features are not compatible with YAML, see the deviations below.

Restrictions
------------
The following restrictions apply for Lys:

- String values must be quoted (except raw strings)
- List items must have their value on the same line (i.e. no new line after `- `)
- The square brackets list syntax from JSON is not allowed, only multi-line `- ` list items are allowed
- The curly braces object syntax from JSON is not allowed
- Document separators `---` are not allowed
- References with `&` and `*` are not allowed
- The `? ` syntax is not allowed
- Folded strings with `>` are not allowed
- Quoted strings can only have the escape sequences: `\\`, `\"`, `\n`, `\r`, `\t`
- Single quoting of strings (without escaping) is not allowed, only double quotes (with escaping) are allowed
- Quoted string cannot span multiple lines, escape sequences `\r` and `\n` must be included for a line break
- Multi-line flow scalars are not allowed, quoted or raw strings must be used
- Value tags are not allowed, numbers must be in plain decimal format (digits with an optional leading minus and an optional decimal fraction, or `.inf`/`-.inf`/`.nan`), no exponential or hexadecimal format
- Date and time values must be in ISO 8601 format: `YYYY-MM-DD"T"HH:MM[:SS[.F]]`, with 1 to 7 fraction digits
- Time offset must be `+/-HH:MM` or `Z` and is only allowed after a full date and time specification, not a time alone
- Line breaks LF and CRLF are allowed, not CR alone
- Omitted (null) values are not allowed for the first property of an object in a list item as the following line would be ambiguous
- Mapping keys (property names) must be plain text, containing any characters except colon, double-quote, pipe, hash or line breaks; they may be empty

Deviations from YAML
--------------------
The following is valid Lys but is not read the same way, or not at all, by a YAML parser:

- Property names may start with characters that have a special meaning at the start of a plain scalar in YAML, like `[`, `{`, `&`, `*`, `!`, `'`, `>`, `%`, `@` or `` ` ``. For example, `[x]: 1` is the property name "[x]" in Lys but a flow sequence as key in YAML.
- Property names may be empty (`: 1`), which YAML does not allow as a plain key.
- Indentation may use tabs, which YAML does not allow. Spaces and tabs are not distinguished, only their number matters.
- The boolean values are `yes` and `no`. YAML 1.2.2 (core schema) reads these as strings; only YAML 1.1 reads them as booleans.
