-- Muestra propia: un error de cada tipo del lexer. L002 va aparte, porque también llega al final.
DECLARE
  v_a NUMBER := 1.2.3;
  v_b VARCHAR2(10) := q' x';
  v_c NUMBER := 1 | 2;
  "" NUMBER;
  aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa NUMBER;
  v_d := "sin cerrar
BEGIN
  NULL;
END;
/
/* comentario sin cerrar
