-- Muestra propia (sin datos de clientes): package de cobros con lo que el lexer debe aceptar.
CREATE OR REPLACE PACKAGE pck_cobros AS
  c_tasa CONSTANT NUMBER(5,2) := 1.5e-2;
  TYPE t_montos IS TABLE OF NUMBER INDEX BY PLS_INTEGER;
  PROCEDURE registrar(p_id IN NUMBER, p_glosa IN VARCHAR2 DEFAULT 'sin glosa');
  FUNCTION total(p_id IN cobro.id%TYPE) RETURN NUMBER;
END pck_cobros;
/
CREATE OR REPLACE PACKAGE BODY pck_cobros AS
  /* Registra un cobro.
     Admite comentarios de varias líneas. */
  PROCEDURE registrar(p_id IN NUMBER, p_glosa IN VARCHAR2 DEFAULT 'sin glosa') IS
    v_texto VARCHAR2(200) := q'[it's "ok"]';
    v_n     NVARCHAR2(20) := N'ñandú';
  BEGIN
    <<recorrer>>
    FOR i IN 1..10 LOOP
      IF MOD(i, 2) = 0 THEN
        CONTINUE recorrer;
      ELSIF i > 8 THEN
        EXIT recorrer;
      END IF;
      INSERT INTO cobro (id, glosa, monto) VALUES (p_id, p_glosa || ' #' || i, i * c_tasa);
    END LOOP recorrer;
  EXCEPTION
    WHEN DUP_VAL_ON_INDEX THEN
      raise_application_error(-20001, 'El cobro ' || p_id || ' ya existe: it''s duplicado');
  END registrar;

  FUNCTION total(p_id IN cobro.id%TYPE) RETURN NUMBER IS
    v_total NUMBER := 0;
  BEGIN
    SELECT NVL(SUM(CASE WHEN monto <> 0 THEN monto ELSE 0 END), 0) INTO v_total
      FROM cobro WHERE id = p_id AND fecha >= SYSDATE - 30;
    RETURN v_total / 1.0d;
  END total;
END pck_cobros;
/
