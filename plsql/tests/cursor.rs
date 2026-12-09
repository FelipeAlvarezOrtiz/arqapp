use plsql::cursor::Cursor;

#[test]
fn avanza_por_bytes_sin_cortar_utf8() {
    let mut c = Cursor::new("añb");
    let mut posiciones = vec![c.pos()];
    while c.bump().is_some() {
        posiciones.push(c.pos());
    }
    assert_eq!(posiciones, [0, 1, 3, 4]); // la ñ ocupa 2 bytes
}

#[test]
fn peek_no_consume_y_peek_nth_mira_adelante() {
    let c = Cursor::new(":=");
    assert_eq!(c.peek(), Some(':'));
    assert_eq!(c.peek_nth(1), Some('='));
    assert_eq!(c.peek_nth(2), None);
    assert_eq!(c.pos(), 0);
}

#[test]
fn eat_while_consume_mientras_se_cumple() {
    let mut c = Cursor::new("  \tx");
    c.eat_while(|ch| ch == ' ' || ch == '\t');
    assert_eq!(c.pos(), 3);
    assert_eq!(c.peek(), Some('x'));
}

#[test]
fn al_final_todo_es_none() {
    let mut c = Cursor::new("");
    assert_eq!(c.peek(), None);
    assert_eq!(c.bump(), None);
    assert!(c.at_end());
}
