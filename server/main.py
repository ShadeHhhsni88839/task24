import json
import re
import secrets
import threading
from pathlib import Path
from typing import Optional

import uvicorn
from fastapi import Depends, FastAPI, Header, HTTPException
from fastapi.exceptions import RequestValidationError
from fastapi.responses import JSONResponse
from pydantic import BaseModel, field_validator

DATA_DIR = Path(__file__).parent / "data"
ADMINS_FILE = DATA_DIR / "admins.json"
EMPLOYEES_FILE = DATA_DIR / "employees.json"
SUBSCRIBERS_FILE = DATA_DIR / "subscribers.json"

lock = threading.Lock()
tokens: dict[str, dict] = {}

app = FastAPI(title="Employees & Subscribers API")


def load(path: Path) -> list:
    with open(path, "r", encoding="utf-8") as f:
        return json.load(f)


def save(path: Path, data: list) -> None:
    with open(path, "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, indent=2)


def init_data() -> None:
    DATA_DIR.mkdir(exist_ok=True)
    if not ADMINS_FILE.exists():
        save(ADMINS_FILE, [{"login": "admin", "password": "admin123"}])
    if not EMPLOYEES_FILE.exists():
        save(EMPLOYEES_FILE, [
            {"code": "E001", "last_name": "Иванов", "first_name": "Иван",
             "middle_name": "Иванович", "login": "ivanov", "password": "ivan123"},
            {"code": "E002", "last_name": "Петрова", "first_name": "Мария",
             "middle_name": "Сергеевна", "login": "petrova", "password": "maria123"},
        ])
    if not SUBSCRIBERS_FILE.exists():
        save(SUBSCRIBERS_FILE, [
            {"id": 1, "last_name": "Сидоров", "first_name": "Алексей",
             "middle_name": "Петрович", "phone": "+79171234567",
             "address": "г. Уфа, ул. Ленина, д. 10, кв. 5",
             "tariff": "Безлимит", "debt": 0.0},
            {"id": 2, "last_name": "Кузнецова", "first_name": "Ольга",
             "middle_name": "Андреевна", "phone": "+79279876543",
             "address": "г. Уфа, пр. Октября, д. 25, кв. 41",
             "tariff": "Стандарт", "debt": 350.5},
            {"id": 3, "last_name": "Гарипов", "first_name": "Рустам",
             "middle_name": "Ринатович", "phone": "+79051112233",
             "address": "г. Уфа, ул. Зорге, д. 3, кв. 12",
             "tariff": "Эконом", "debt": 120.0},
        ])


NAME_RE = re.compile(r"^[A-Za-zА-Яа-яЁё]+(?:[ \-][A-Za-zА-Яа-яЁё]+)*$")
CODE_RE = re.compile(r"^[A-Za-z0-9]{3,10}$")
LOGIN_RE = re.compile(r"^[A-Za-z0-9_.]{3,30}$")
PHONE_RE = re.compile(r"^\+?[0-9]{10,15}$")


def check_name(v: str, label: str) -> str:
    v = (v or "").strip()
    if not v:
        raise ValueError(f"{label} не может быть пустым")
    if len(v) > 50 or not NAME_RE.match(v):
        raise ValueError(f"{label}: допустимы только буквы, пробел и дефис (до 50 символов)")
    return v


class EmployeeIn(BaseModel):
    code: str
    last_name: str
    first_name: str
    middle_name: str
    login: str
    password: Optional[str] = None

    @field_validator("code")
    @classmethod
    def v_code(cls, v):
        v = (v or "").strip()
        if not CODE_RE.match(v):
            raise ValueError("Шифр сотрудника: 3-10 латинских букв или цифр")
        return v.upper()

    @field_validator("last_name")
    @classmethod
    def v_ln(cls, v):
        return check_name(v, "Фамилия")

    @field_validator("first_name")
    @classmethod
    def v_fn(cls, v):
        return check_name(v, "Имя")

    @field_validator("middle_name")
    @classmethod
    def v_mn(cls, v):
        return check_name(v, "Отчество")

    @field_validator("login")
    @classmethod
    def v_login(cls, v):
        v = (v or "").strip()
        if not LOGIN_RE.match(v):
            raise ValueError("Логин: 3-30 символов (латиница, цифры, _ и .)")
        return v

    @field_validator("password")
    @classmethod
    def v_pass(cls, v):
        if v is not None and v != "" and not (4 <= len(v) <= 50):
            raise ValueError("Пароль: от 4 до 50 символов")
        return v


class SubscriberIn(BaseModel):
    last_name: str
    first_name: str
    middle_name: str
    phone: str
    address: str
    tariff: str
    debt: float

    @field_validator("last_name")
    @classmethod
    def v_ln(cls, v):
        return check_name(v, "Фамилия")

    @field_validator("first_name")
    @classmethod
    def v_fn(cls, v):
        return check_name(v, "Имя")

    @field_validator("middle_name")
    @classmethod
    def v_mn(cls, v):
        return check_name(v, "Отчество")

    @field_validator("phone")
    @classmethod
    def v_phone(cls, v):
        v = re.sub(r"[\s\-()]", "", v or "")
        if not PHONE_RE.match(v):
            raise ValueError("Телефон: 10-15 цифр, можно с + в начале")
        return v

    @field_validator("address")
    @classmethod
    def v_addr(cls, v):
        v = (v or "").strip()
        if not (5 <= len(v) <= 200):
            raise ValueError("Адрес: от 5 до 200 символов")
        return v

    @field_validator("tariff")
    @classmethod
    def v_tariff(cls, v):
        v = (v or "").strip()
        if not (1 <= len(v) <= 50):
            raise ValueError("Тарифный план: от 1 до 50 символов")
        return v

    @field_validator("debt")
    @classmethod
    def v_debt(cls, v):
        if v < 0:
            raise ValueError("Задолженность не может быть отрицательной")
        if v > 1_000_000:
            raise ValueError("Задолженность слишком большая (максимум 1 000 000)")
        return round(v, 2)


@app.exception_handler(RequestValidationError)
async def validation_handler(request, exc: RequestValidationError):
    msgs = []
    for e in exc.errors():
        msg = str(e.get("msg", "")).replace("Value error, ", "")
        msgs.append(msg)
    return JSONResponse(status_code=422, content={"detail": "; ".join(msgs)})


class LoginIn(BaseModel):
    login: str
    password: str


def current_user(authorization: Optional[str] = Header(default=None)) -> dict:
    if not authorization or not authorization.startswith("Bearer "):
        raise HTTPException(401, "Требуется авторизация")
    user = tokens.get(authorization[7:])
    if not user:
        raise HTTPException(401, "Недействительный токен, войдите заново")
    return user


def admin_only(user: dict = Depends(current_user)) -> dict:
    if user["role"] != "ADMIN":
        raise HTTPException(403, "Доступ запрещён: нужны права администратора")
    return user


@app.post("/api/auth/login")
def login(data: LoginIn):
    with lock:
        for a in load(ADMINS_FILE):
            if a["login"] == data.login and a["password"] == data.password:
                role = "ADMIN"
                break
        else:
            for e in load(EMPLOYEES_FILE):
                if e["login"] == data.login and e["password"] == data.password:
                    role = "EMPLOYEE"
                    break
            else:
                raise HTTPException(401, "Неверный логин или пароль")
    token = secrets.token_hex(16)
    tokens[token] = {"login": data.login, "role": role}
    return {"token": token, "role": role, "login": data.login}


def public_employee(e: dict) -> dict:
    return {k: v for k, v in e.items() if k != "password"}


def login_taken(login_: str, skip_code: Optional[str] = None) -> bool:
    if any(a["login"] == login_ for a in load(ADMINS_FILE)):
        return True
    return any(e["login"] == login_ and e["code"] != skip_code for e in load(EMPLOYEES_FILE))


@app.get("/api/employees")
def get_employees(user: dict = Depends(admin_only)):
    with lock:
        return [public_employee(e) for e in load(EMPLOYEES_FILE)]


@app.get("/api/employees/{code}")
def get_employee(code: str, user: dict = Depends(admin_only)):
    with lock:
        for e in load(EMPLOYEES_FILE):
            if e["code"] == code.upper():
                return public_employee(e)
    raise HTTPException(404, "Сотрудник не найден")


@app.post("/api/employees", status_code=201)
def create_employee(data: EmployeeIn, user: dict = Depends(admin_only)):
    if not data.password:
        raise HTTPException(422, "Пароль обязателен при добавлении сотрудника")
    with lock:
        items = load(EMPLOYEES_FILE)
        if any(e["code"] == data.code for e in items):
            raise HTTPException(409, f"Сотрудник с шифром {data.code} уже существует")
        if login_taken(data.login):
            raise HTTPException(409, f"Логин «{data.login}» уже занят")
        item = data.model_dump()
        items.append(item)
        save(EMPLOYEES_FILE, items)
    return public_employee(item)


@app.put("/api/employees/{code}")
def update_employee(code: str, data: EmployeeIn, user: dict = Depends(admin_only)):
    code = code.upper()
    if data.code != code:
        raise HTTPException(400, "Шифр сотрудника изменять нельзя")
    with lock:
        items = load(EMPLOYEES_FILE)
        for i, e in enumerate(items):
            if e["code"] == code:
                if login_taken(data.login, skip_code=code):
                    raise HTTPException(409, f"Логин «{data.login}» уже занят")
                new = data.model_dump()
                if not new.get("password"):
                    new["password"] = e["password"]
                items[i] = new
                save(EMPLOYEES_FILE, items)
                return public_employee(new)
    raise HTTPException(404, "Сотрудник не найден")


@app.delete("/api/employees/{code}")
def delete_employee(code: str, user: dict = Depends(admin_only)):
    code = code.upper()
    with lock:
        items = load(EMPLOYEES_FILE)
        rest = [e for e in items if e["code"] != code]
        if len(rest) == len(items):
            raise HTTPException(404, "Сотрудник не найден")
        save(EMPLOYEES_FILE, rest)
    return {"ok": True}


@app.get("/api/subscribers")
def get_subscribers(last_name: str = "", first_name: str = "", middle_name: str = "",
                    user: dict = Depends(current_user)):
    with lock:
        items = load(SUBSCRIBERS_FILE)

    def match(field: str, query: str) -> bool:
        return query.strip().lower() in field.lower()

    return [s for s in items
            if match(s["last_name"], last_name)
            and match(s["first_name"], first_name)
            and match(s["middle_name"], middle_name)]


@app.get("/api/subscribers/{sid}")
def get_subscriber(sid: int, user: dict = Depends(current_user)):
    with lock:
        for s in load(SUBSCRIBERS_FILE):
            if s["id"] == sid:
                return s
    raise HTTPException(404, "Абонент не найден")


@app.post("/api/subscribers", status_code=201)
def create_subscriber(data: SubscriberIn, user: dict = Depends(admin_only)):
    with lock:
        items = load(SUBSCRIBERS_FILE)
        if any(s["phone"] == data.phone for s in items):
            raise HTTPException(409, "Абонент с таким номером телефона уже существует")
        item = {"id": max((s["id"] for s in items), default=0) + 1, **data.model_dump()}
        items.append(item)
        save(SUBSCRIBERS_FILE, items)
    return item


@app.put("/api/subscribers/{sid}")
def update_subscriber(sid: int, data: SubscriberIn, user: dict = Depends(admin_only)):
    with lock:
        items = load(SUBSCRIBERS_FILE)
        for i, s in enumerate(items):
            if s["id"] == sid:
                if any(x["phone"] == data.phone and x["id"] != sid for x in items):
                    raise HTTPException(409, "Абонент с таким номером телефона уже существует")
                items[i] = {"id": sid, **data.model_dump()}
                save(SUBSCRIBERS_FILE, items)
                return items[i]
    raise HTTPException(404, "Абонент не найден")


@app.delete("/api/subscribers/{sid}")
def delete_subscriber(sid: int, user: dict = Depends(admin_only)):
    with lock:
        items = load(SUBSCRIBERS_FILE)
        rest = [s for s in items if s["id"] != sid]
        if len(rest) == len(items):
            raise HTTPException(404, "Абонент не найден")
        save(SUBSCRIBERS_FILE, rest)
    return {"ok": True}


init_data()

if __name__ == "__main__":
    uvicorn.run(app, host="127.0.0.1", port=8000)
