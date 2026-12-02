program TurboPascalRandomHarness;

var
  seed: LongInt;
  count: Integer;
  rangeValue: Integer;
  parseError: Integer;
  index: Integer;
begin
  if ParamCount <> 3 then begin
    WriteLn('Usage: TPRAND.EXE <seed> <count> <range>');
    Halt(2);
  end;

  Val(ParamStr(1), seed, parseError);
  if parseError <> 0 then begin
    WriteLn('Invalid seed.');
    Halt(2);
  end;
  Val(ParamStr(2), count, parseError);
  if (parseError <> 0) or (count < 0) then begin
    WriteLn('Invalid count.');
    Halt(2);
  end;
  Val(ParamStr(3), rangeValue, parseError);
  if (parseError <> 0) or (rangeValue <= 0) then begin
    WriteLn('Invalid range.');
    Halt(2);
  end;

  RandSeed := seed;
  for index := 1 to count do
    WriteLn(Random(rangeValue));
end.
